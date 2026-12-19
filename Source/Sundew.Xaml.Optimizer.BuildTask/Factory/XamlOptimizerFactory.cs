// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlOptimizerFactory.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Factory;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Sundew.Base;
using Sundew.Xaml.Optimization;
using Sundew.Xaml.Optimization.Xml;
using Sundew.Xaml.Optimizer.BuildTask.Reflection;
using Sundew.Xaml.Optimizer.BuildTask.Settings;

/// <summary>Prepares optimizer runners.</summary>
public class XamlOptimizerFactory
{
    private readonly IXamlOptimizerFactoryReporter xamlOptimizerFactoryReporter;

    /// <summary>Initializes a new instance of the <see cref="XamlOptimizerFactory"/> class.</summary>
    /// <param name="xamlOptimizerFactoryReporter">The xaml optimizer factory reporter.</param>
    public XamlOptimizerFactory(IXamlOptimizerFactoryReporter xamlOptimizerFactoryReporter)
    {
        this.xamlOptimizerFactoryReporter = xamlOptimizerFactoryReporter;
    }

    /// <summary>Prepares the optimizers.</summary>
    /// <param name="assemblyResolver">The assembly resolver.</param>
    /// <param name="xamlPlatformInfo">The framework xml definitions.</param>
    /// <param name="optimizationAssemblies">The optimization assemblies.</param>
    /// <param name="sxoSettings">The sxo settings.</param>
    /// <returns>The optimization runners.</returns>
    public IEnumerable<IXamlOptimizer> CreateXamlOptimizers(
        AssemblyResolver assemblyResolver,
        XamlPlatformInfo xamlPlatformInfo,
        IReadOnlyList<(string Path, AssemblyName AssemblyName)> optimizationAssemblies,
        IReadOnlyCollection<SxoSettings> sxoSettings)
    {
        return this.CreateXamlOptimizers(
            assemblyResolver,
            xamlPlatformInfo,
            optimizationAssemblies.Select(x => new OptimizerAssembly(x.Path, x.AssemblyName, false, false)).ToArray(),
            sxoSettings,
            false);
    }

    /// <summary>Prepares the optimizers.</summary>
    /// <param name="assemblyResolver">The assembly resolver.</param>
    /// <param name="xamlPlatformInfo">The framework xml definitions.</param>
    /// <param name="optimizerAssemblies">The optimizer assemblies, with what their Sxo items declare.</param>
    /// <param name="sxoSettings">The sxo settings.</param>
    /// <param name="isAnalysisOnly">If <c>true</c>, only the optimizers of assemblies that opted in to design-time analysis are created.</param>
    /// <returns>The optimization runners.</returns>
    /// <remarks>
    /// An optimizer runs if a .sxos file enables it, as before. In addition, every optimizer of an assembly whose Sxo
    /// item declares EnabledByDefault runs with empty settings, unless a .sxos file names it, in which case the .sxos
    /// file decides, so that a package can bring its optimizer without any settings file in the consuming project.
    /// </remarks>
    internal IEnumerable<IXamlOptimizer> CreateXamlOptimizers(
        AssemblyResolver assemblyResolver,
        XamlPlatformInfo xamlPlatformInfo,
        IReadOnlyList<OptimizerAssembly> optimizerAssemblies,
        IReadOnlyCollection<SxoSettings> sxoSettings,
        bool isAnalysisOnly)
    {
        var xamlOptimizerTypes = optimizerAssemblies
            .SelectMany(optimizerAssembly => assemblyResolver.Load(optimizerAssembly.AssemblyName, optimizerAssembly.Path).ExportedTypes
                .Where(type => typeof(IXamlOptimizer).IsAssignableFrom(type))
                .Select(type => (Type: type, OptimizerAssembly: optimizerAssembly)))
            .Where(x => !isAnalysisOnly || x.OptimizerAssembly.RunsInDesignTimeBuild)
            .ToList();
        foreach (var sxoSetting in sxoSettings)
        {
            foreach (var enabledOptimizer in sxoSetting.Optimizers.Where(x => x.IsEnabled))
            {
                foreach (var xamlOptimizer in xamlOptimizerTypes
                             .Where(x => x.Type.Name.EndsWith(enabledOptimizer.Name))
                             .Select(x => this.CreateIfSupported(x.Type, enabledOptimizer.Settings, xamlPlatformInfo)))
                {
                    if (xamlOptimizer != null)
                    {
                        yield return xamlOptimizer;
                    }
                }
            }
        }

        var namedOptimizers = sxoSettings.SelectMany(x => x.Optimizers).Select(x => x.Name).ToArray();
        foreach (var xamlOptimizer in xamlOptimizerTypes
                     .Where(x => x.OptimizerAssembly.IsEnabledByDefault && x.Type is { IsAbstract: false, IsInterface: false })
                     .Where(x => !namedOptimizers.Any(name => x.Type.Name.EndsWith(name)))
                     .Select(x => this.CreateIfSupported(x.Type, new JObject(), xamlPlatformInfo)))
        {
            if (xamlOptimizer != null)
            {
                yield return xamlOptimizer;
            }
        }
    }

    private static IXamlOptimizer CreateXamlOptimizer(Type type, JObject settings)
    {
        var constructorInfos = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public)
            .OrderByDescending(x => x.GetParameters().Length);
        foreach (var constructorInfo in constructorInfos)
        {
            var parameterInfos = constructorInfo.GetParameters();
            object[] arguments = new object[parameterInfos.Length];
            switch (parameterInfos.Length)
            {
                case 1:
                    FillArgument(arguments, parameterInfos, settings, 0);
                    return (IXamlOptimizer)constructorInfo.Invoke(arguments);
                case 0:
                    return (IXamlOptimizer)constructorInfo.Invoke(arguments);
                default:
                    continue;
            }
        }

        throw new NotSupportedException($"Could not create the type: {type}");
    }

    private static void FillArgument(object[] arguments, ParameterInfo[] parameterInfos, JObject settings, int index)
    {
        var parameterInfo = parameterInfos[index];
        if (parameterInfo.ParameterType == typeof(JObject))
        {
            arguments[index] = settings;
        }
        else
        {
            var argument = settings.ToObject(parameterInfo.ParameterType);
            if (argument.HasValue)
            {
                arguments[index] = argument;
            }
            else
            {
                throw new NotSupportedException($"Could not create the type: {parameterInfo.ParameterType} for parameter: {parameterInfo.Name}");
            }
        }
    }

    private IXamlOptimizer? CreateIfSupported(Type type, JObject settings, XamlPlatformInfo xamlPlatformInfo)
    {
        var xamlOptimizer = CreateXamlOptimizer(type, settings);
        if (!xamlOptimizer.SupportedPlatforms.Contains(xamlPlatformInfo.XamlPlatform))
        {
            return null;
        }

        this.xamlOptimizerFactoryReporter.FoundOptimizer(xamlOptimizer.GetType());
        return xamlOptimizer;
    }
}
