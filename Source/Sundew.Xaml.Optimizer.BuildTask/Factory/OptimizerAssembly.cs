// --------------------------------------------------------------------------------------------------------------------
// <copyright file="OptimizerAssembly.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Factory;

using System.Reflection;

/// <summary>
/// An assembly named by a Sxo item, with what the item declares about it.
/// </summary>
/// <param name="Path">The path.</param>
/// <param name="AssemblyName">The assembly name.</param>
/// <param name="IsEnabledByDefault">A value indicating whether its optimizers run without a .sxos file enabling them (Sxo metadata EnabledByDefault).</param>
/// <param name="RunsInDesignTimeBuild">A value indicating whether its optimizers run for analysis in design-time builds (Sxo metadata DesignTimeAnalysis).</param>
internal sealed record OptimizerAssembly(string Path, AssemblyName AssemblyName, bool IsEnabledByDefault, bool RunsInDesignTimeBuild);
