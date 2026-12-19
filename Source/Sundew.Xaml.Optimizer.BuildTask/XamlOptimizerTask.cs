// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlOptimizerTask.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Sundew.Base;
using Sundew.Base.Collections;
using Sundew.Base.Collections.Linq;
using Sundew.Xaml.Optimization;
using Sundew.Xaml.Optimization.Xml;
using Sundew.Xaml.Optimizer.BuildTask.Factory;
using Sundew.Xaml.Optimizer.BuildTask.Internal;
using Sundew.Xaml.Optimizer.BuildTask.Internal.Build;
using Sundew.Xaml.Optimizer.BuildTask.Logging;
using Sundew.Xaml.Optimizer.BuildTask.Reflection;
using Sundew.Xaml.Optimizer.BuildTask.Reflection.Internal;
using Sundew.Xaml.Optimizer.BuildTask.Settings;
using Sundew.Xaml.Optimizer.BuildTask.Xaml;
using Task = Microsoft.Build.Utilities.Task;

/// <summary>
/// MsBuild task that analyzes and optimizes Pages, ApplicationDefinitions and EmbeddedXamlResources.
/// </summary>
/// <seealso cref="Microsoft.Build.Utilities.Task" />
public sealed class XamlOptimizerTask : Task
{
    /// <summary>Gets or sets the optimizers.</summary>
    [Required]
    public required ITaskItem[] Optimizers { get; set; }

    /// <summary>Gets or sets the reference paths.</summary>
    /// <value>The reference paths.</value>
    [Required]
    public required ITaskItem[] ReferencePaths { get; set; }

    /// <summary>Gets or sets the package references.</summary>
    /// <value>The package references.</value>
    [Required]
    public required ITaskItem[] PackageReferences { get; set; }

    /// <summary>Gets or sets the compiles.</summary>
    /// <value>The compiles.</value>
    [Required]
    public required ITaskItem[] Compiles { get; set; } = [];

    /// <summary>Gets or sets the target platform identifier.</summary>
    /// <value>
    /// The target platform identifier, which is empty for a target framework without a platform, such as the net11.0
    /// an Avalonia desktop app targets.
    /// </value>
    public string? TargetPlatformIdentifier { get; set; }

    /// <summary>Gets or sets the solution directory.</summary>
    /// <value>
    /// The solution directory, which is empty or *Undefined* when the project is built on its own, in which case the
    /// nearest directory above the project with a solution file is used.
    /// </value>
    public string? SolutionDirectory { get; set; }

    /// <summary>Gets or sets the project directory.
    /// </summary>
    /// <value>
    /// The project directory.
    /// </value>
    [Required]
    public required string ProjectDirectory { get; set; }

    /// <summary>Gets or sets the assembly name.
    /// </summary>
    /// <value>
    /// The assembly name.
    /// </value>
    [Required]
    public required string AssemblyName { get; set; }

    /// <summary>Gets or sets the root namespace.
    /// </summary>
    /// <value>
    /// The root namespace.
    /// </value>
    [Required]
    public required string RootNamespace { get; set; }

    /// <summary>
    /// Gets or sets the intermediate output path, being the path the markup compiler resolves its generated files
    /// against.
    /// </summary>
    /// <value>
    /// The intermediate output path.
    /// </value>
    [Required]
    public required string IntermediateOutputPath { get; set; }

    /// <summary>
    /// Gets or sets the base intermediate output path, being the root of the staging directory.
    /// </summary>
    /// <value>
    /// The base intermediate output path.
    /// </value>
    [Required]
    public required string BaseIntermediateOutputPath { get; set; }

    /// <summary>
    /// Gets or sets the staging directory, overriding the directory the optimizer would otherwise derive.
    /// </summary>
    /// <value>
    /// The staging directory.
    /// </value>
    public string? SxoIntermediateOutputPath { get; set; }

    /// <summary>
    /// Gets or sets the application definitions.
    /// </summary>
    /// <value>
    /// The application definitions.
    /// </value>
    [Required]
    public required ITaskItem[] ApplicationDefinitions { get; set; }

    /// <summary>
    /// Gets or sets the Avalonia Xaml.
    /// </summary>
    /// <value>
    /// The pages.
    /// </value>
    [Required]
    public required ITaskItem[] AvaloniaXaml { get; set; }

    /// <summary>
    /// Gets or sets the Maui Xaml.
    /// </summary>
    /// <value>
    /// The pages.
    /// </value>
    [Required]
    public required ITaskItem[] MauiXaml { get; set; }

    /// <summary>
    /// Gets or sets the pages.
    /// </summary>
    /// <value>
    /// The pages.
    /// </value>
    [Required]
    public required ITaskItem[] Pages { get; set; }

    /// <summary>
    /// Gets or sets the embedded xaml resources.
    /// </summary>
    /// <value>
    /// The embedded xaml resources.
    /// </value>
    [Required]
    public required ITaskItem[] EmbeddedXamlResources { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether WPF is used.
    /// </summary>
    public bool UseWPF { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether WinUI is used.
    /// </summary>
    public bool UseWinUI { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Maui is used.
    /// </summary>
    public bool UseMaui { get; set; }

    /// <summary>Gets or sets a value indicating whether this <see cref="XamlOptimizerTask"/> starts debugging before running.</summary>
    /// <value>
    ///   <c>true</c> if debug; otherwise, <c>false</c>.</value>
    public bool Debug { get; set; }

    /// <summary>Gets or sets a value indicating whether this <see cref="XamlOptimizerTask"/> starts debugging on error.</summary>
    /// <value>
    ///   <c>true</c> if debug; otherwise, <c>false</c>.</value>
    public bool DebugOnError { get; set; }

    /// <summary>Gets or sets the max parallelization.</summary>
    public string? MaxParallelization { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether warnings are treated as errors.
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether only diagnostics are wanted, as in a design-time build.
    /// Only the optimizers of Sxo items with DesignTimeAnalysis="true" run, nothing is staged or written, and every
    /// output is empty, so the project keeps its source xaml.
    /// </summary>
    public bool AnalyzeOnly { get; set; }

    /// <summary>
    /// Gets the optimized Avalonia Xaml.
    /// </summary>
    /// <value>
    /// The optimized pages.
    /// </value>
    [Output]
    public ITaskItem[]? OptimizedAvaloniaXaml { get; private set; }

    /// <summary>
    /// Gets the obsolete Avalonia xaml.
    /// </summary>
    /// <value>
    /// The obsolete pages.
    /// </value>
    [Output]
    public ITaskItem[]? ObsoleteAvaloniaXaml { get; private set; }

    /// <summary>
    /// Gets the optimized Maui Xaml.
    /// </summary>
    /// <value>
    /// The optimized pages.
    /// </value>
    [Output]
    public ITaskItem[]? OptimizedMauiXaml { get; private set; }

    /// <summary>
    /// Gets the obsolete Maui xaml.
    /// </summary>
    /// <value>
    /// The obsolete pages.
    /// </value>
    [Output]
    public ITaskItem[]? ObsoleteMauiXaml { get; private set; }

    /// <summary>
    /// Gets the optimized pages.
    /// </summary>
    /// <value>
    /// The optimized pages.
    /// </value>
    [Output]
    public ITaskItem[]? OptimizedPages { get; private set; }

    /// <summary>
    /// Gets the obsolete pages.
    /// </summary>
    /// <value>
    /// The obsolete pages.
    /// </value>
    [Output]
    public ITaskItem[]? ObsoletePages { get; private set; }

    /// <summary>
    /// Gets the optimized application definitions.
    /// </summary>
    /// <value>
    /// The optimized application definitions.
    /// </value>
    [Output]
    public ITaskItem[]? OptimizedApplicationDefinitions { get; private set; }

    /// <summary>
    /// Gets the obsolete application definitions.
    /// </summary>
    /// <value>
    /// The obsolete application definitions.
    /// </value>
    [Output]
    public ITaskItem[]? ObsoleteApplicationDefinitions { get; private set; }

    /// <summary>
    /// Gets the optimized embedded xaml resources.
    /// </summary>
    /// <value>
    /// The optimized embedded xaml resources.
    /// </value>
    [Output]
    public ITaskItem[]? OptimizedEmbeddedXamlResources { get; private set; }

    /// <summary>
    /// Gets the obsolete embedded xaml resources.
    /// </summary>
    /// <value>
    /// The obsolete embedded xaml resources.
    /// </value>
    [Output]
    public ITaskItem[]? ObsoleteEmbeddedXamlResources { get; private set; }

    /// <summary>Gets the new pages.</summary>
    [Output]
    public ITaskItem[]? NewPages { get; private set; }

    /// <summary>Gets the new avalonia xaml.</summary>
    [Output]
    public ITaskItem[]? NewAvaloniaXaml { get; private set; }

    /// <summary>Gets the new maui xaml.</summary>
    [Output]
    public ITaskItem[]? NewMauiXaml { get; private set; }

    /// <summary>Gets the new embedded resources.</summary>
    [Output]
    public ITaskItem[]? NewEmbeddedResources { get; private set; }

    /// <summary>Gets the new compiles.</summary>
    [Output]
    public ITaskItem[]? NewCompiles { get; private set; }

    /// <summary>Gets the new additional files.</summary>
    [Output]
    public ITaskItem[]? NewAdditionalFiles { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the set of optimized xaml files changed, in which case the markup compiler's
    /// incremental state has to be discarded.
    /// </summary>
    [Output]
    public bool MarkupCompileStateInvalidated { get; private set; }

    /// <summary>
    /// Executes the xaml resource optimization.
    /// </summary>
    /// <returns>
    /// true if the task successfully executed; otherwise, false.
    /// </returns>
    public override bool Execute()
    {
        if (this.Debug)
        {
            System.Diagnostics.Debugger.Launch();
        }

        this.Log.LogMessage(MessageImportance.Normal, LogMessages.StartingOptimization);
        try
        {
            var xamlPlatform = XamlPlatformProvider.DetectFramework(this.UseMaui, this.UseWPF, this.UseWinUI, this.TargetPlatformIdentifier, this.PackageReferences);
            var xamlPlatformInfo = XamlPlatformInfoProvider.GetXamlPlatformInfo(xamlPlatform);
            var logger = new MsBuildLogger(this.Log);
            var xamlOptimizerFactory = new XamlOptimizerFactory(logger);
            var compiles = new TaskItemLazyList<TaskItemFileReference>(
                this.Compiles,
                (x, index) => new TaskItemFileReference(x, BuildAction.Compile));
            var assemblyReferences =
                new TaskItemLazyList<AssemblyReference>(
                    this.ReferencePaths,
                    (x, index) => new AssemblyReference(x));
            var (stagingDirectory, pivot) = StagingDirectoryProvider.Resolve(
                this.ProjectDirectory,
                this.BaseIntermediateOutputPath,
                this.IntermediateOutputPath,
                this.SxoIntermediateOutputPath);
            this.Log.LogMessage(MessageImportance.Normal, LogMessages.StagingDirectoryResolved, pivot, stagingDirectory.FullName);
            if (this.AnalyzeOnly)
            {
                this.Log.LogMessage(MessageImportance.Normal, LogMessages.AnalysisOnly);
            }

            // The staging directory is no longer emptied up front: a staged file that is rewritten with the same content
            // keeps its timestamp, so that the markup compiler and csc see no change, and the files this build did not
            // stage are removed afterwards by RemoveStaleStagedFiles.
            var sxoSettings = new SettingsProvider(logger).GetSettings(this.ProjectDirectory);
            var xamlOptimizerPaths = this.Optimizers
                .GroupBy(x => Path.GetFullPath(x.ItemSpec), StringComparer.OrdinalIgnoreCase)
                .Select(x => new OptimizerAssembly(
                    x.Key,
                    System.Reflection.AssemblyName.GetAssemblyName(x.Key),
                    x.Any(item => IsTrue(item.GetMetadata(MetadataNames.EnabledByDefault))),
                    x.Any(item => IsTrue(item.GetMetadata(MetadataNames.DesignTimeAnalysis)))))
                .ToArray();
            var searchPaths = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)?.ToEnumerable()
                .WhereNotNull().ToArray() ?? [];
            using (var assemblyResolver =
                   new AssemblyResolver(searchPaths, xamlOptimizerPaths.Select(x => (x.Path, x.AssemblyName)).ToArray(), new OverriddenAssemblyProvider()))
            {
                this.Optimize(
                    xamlPlatformInfo,
                    xamlOptimizerFactory,
                    compiles,
                    assemblyReferences,
                    stagingDirectory,
                    sxoSettings,
                    xamlOptimizerPaths,
                    assemblyResolver);
            }

            if (!this.AnalyzeOnly)
            {
                this.RemoveStaleStagedFiles(stagingDirectory);
                this.EvictOrphanedMarkupCompileOutput(stagingDirectory);
            }
        }
        catch (XamlOptimizerException e)
        {
            this.LogXamlOptimizerException(e);
            return !this.Log.HasLoggedErrors;
        }
        catch (AggregateException aggregateException)
        {
            foreach (var innerException in aggregateException.Flatten().InnerExceptions)
            {
                if (innerException is XamlOptimizerException xamlOptimizerException)
                {
                   this.LogXamlOptimizerException(xamlOptimizerException);
                }
                else
                {
                    this.LogException(innerException);
                }
            }

            return !this.Log.HasLoggedErrors;
        }
        catch (Exception e)
        {
            this.LogException(e);
            return !this.Log.HasLoggedErrors;
        }

        this.Log.LogMessage(MessageImportance.Normal, LogMessages.OptimizationCompleted);

        // An optimizer reports its findings as diagnostics. An error among them has to fail the task, so that the build
        // stops here rather than in the markup compiler or csc, with errors about the staged xaml or none at all.
        // A design-time analysis logs no errors (see DiagnosticSeverityResolver), so it never fails the design-time build.
        return !this.Log.HasLoggedErrors;
    }

    private static async System.Threading.Tasks.Task AddAdditionalFiles(
        IReadOnlyCollection<AdditionalFile> additionalFiles,
        NewItems<List<ITaskItem>> newItems)
    {
        foreach (var additionalFile in additionalFiles)
        {
            var directory = additionalFile.FileInfo.Directory;
            if (directory is { Exists: false })
            {
                Directory.CreateDirectory(directory.FullName);
            }

            await FileHelper.WriteAllTextAsync(additionalFile.FileInfo.FullName, additionalFile.Content).ConfigureAwait(false);

            var taskItem = new TaskItem(additionalFile.FileInfo.FullName);
            if (additionalFile.Link.HasValue)
            {
                taskItem.SetMetadata(MetadataNames.Link, additionalFile.Link);
            }

            switch (additionalFile.ItemType)
            {
                case ItemType.Compile:
                    newItems.CompileItems.Add(taskItem);
                    break;
                case ItemType.Page:
                    newItems.PageItems.Add(taskItem);
                    break;
                case ItemType.EmbeddedResource:
                    newItems.EmbeddedResourceItems.Add(taskItem);
                    break;
                case ItemType.AdditionalFile:
                    newItems.AdditionalFileItems.Add(taskItem);
                    break;
                case ItemType.AvaloniaXaml:
                    newItems.AvaloniaXamlItems.Add(taskItem);
                    break;
                case ItemType.MauiXaml:
                    newItems.MauiXamlItems.Add(taskItem);
                    break;
            }
        }
    }

    private static bool IsTrue(string? value)
    {
        return string.Equals(value?.Trim(), bool.TrueString, StringComparison.OrdinalIgnoreCase);
    }

    private static List<TaskItemChanges>? GetTaskItems(
        XamlFileChange xamlFileChange,
        ApplicationXamlItems<List<TaskItemChanges>> applicationXamlTaskItems)
    {
        return xamlFileChange.File.Reference.BuildAction switch
        {
            BuildAction.Page => applicationXamlTaskItems.PageItems,
            BuildAction.AssemblyReference => null,
            BuildAction.Compile => null,
            BuildAction.MauiXaml => applicationXamlTaskItems.MauiXamlItems,
            BuildAction.AvaloniaXaml => applicationXamlTaskItems.AvaloniaXamlItems,
            BuildAction.EmbeddedResource => applicationXamlTaskItems.EmbeddedResourceItems,
            BuildAction.ApplicationDefinition => applicationXamlTaskItems.ApplicationDefinition,
            _ => null,
        };
    }

    private static string GetLinkPath(IFileReference fileReference)
    {
        var link = fileReference[MetadataNames.Link];
        if (string.IsNullOrEmpty(link))
        {
            link = fileReference[MetadataNames.Identity];
        }

        return link;
    }

    private void Optimize(
        XamlPlatformInfo xamlPlatformInfo,
        XamlOptimizerFactory xamlOptimizerFactory,
        TaskItemLazyList<TaskItemFileReference> compiles,
        TaskItemLazyList<AssemblyReference> assemblyReferences,
        DirectoryInfo stagingDirectory,
        IReadOnlyCollection<SxoSettings> sxoSettings,
        IReadOnlyList<OptimizerAssembly> xamlOptimizerAssemblies,
        AssemblyResolver assemblyResolver)
    {
        var pages = this.Pages.Select((x, i) => new TaskItemFileReference(x, BuildAction.Page));
        var avaloniaXaml =
            this.AvaloniaXaml.Select((x, i) => new TaskItemFileReference(x, BuildAction.AvaloniaXaml));
        var mauiXaml = this.MauiXaml.Select((x, i) => new TaskItemFileReference(x, BuildAction.MauiXaml));
        var embeddedXamlResources =
            this.EmbeddedXamlResources.Select((x, i) => new TaskItemFileReference(x, BuildAction.EmbeddedResource));
        var applicationDefinitions = this.ApplicationDefinitions.Select((x, i) =>
            new TaskItemFileReference(x, BuildAction.ApplicationDefinition));

        var newItems = new NewItems<List<ITaskItem>>(() => new List<ITaskItem>());
        var pagesData = pages.ToArray(XamlFileProvider.InternalLoadAsync);
        var avaloniaXamlData = avaloniaXaml.ToArray(XamlFileProvider.InternalLoadAsync);
        var mauiXamlData = mauiXaml.ToArray(XamlFileProvider.InternalLoadAsync);
        var embeddedXamlResourcesData = embeddedXamlResources.ToArray(XamlFileProvider.InternalLoadAsync);
        var applicationDefinitionsData = applicationDefinitions.ToArray(XamlFileProvider.InternalLoadAsync);
        System.Threading.Tasks.Task.WaitAll(pagesData.Concat(avaloniaXamlData, mauiXamlData, embeddedXamlResourcesData, applicationDefinitionsData));
        var applicationXamlItems = new ApplicationXamlItems<IEnumerable<TaskItemXamlFile>>(
            System.Threading.Tasks.Task.WhenAll(pagesData).Result,
            System.Threading.Tasks.Task.WhenAll(avaloniaXamlData).Result,
            System.Threading.Tasks.Task.WhenAll(mauiXamlData).Result,
            System.Threading.Tasks.Task.WhenAll(embeddedXamlResourcesData).Result,
            System.Threading.Tasks.Task.WhenAll(applicationDefinitionsData).Result);

        var xamlFileProvider = new XamlFileProvider(
            applicationXamlItems.PageItems
                .Concat(
                    applicationXamlItems.AvaloniaXamlItems,
                    applicationXamlItems.MauiXamlItems,
                    applicationXamlItems.EmbeddedResourceItems,
                    applicationXamlItems.ApplicationDefinition),
            this.MaxParallelization.HasValue && int.TryParse(this.MaxParallelization, out var maxParallelization) ? maxParallelization : Environment.ProcessorCount);

        var projectInfo = new ProjectInfo(this.AssemblyName, this.RootNamespace, new DirectoryInfo(this.ProjectDirectory), new DirectoryInfo(SolutionDirectoryResolver.Resolve(this.SolutionDirectory, this.ProjectDirectory)), stagingDirectory, assemblyReferences, compiles, xamlFileProvider, this.Debug);
        var xamlOptimizers = xamlOptimizerFactory
            .CreateXamlOptimizers(assemblyResolver, xamlPlatformInfo, xamlOptimizerAssemblies, sxoSettings, this.AnalyzeOnly)
            .ToArray();
        if (xamlOptimizers.Length == 0 && !this.AnalyzeOnly)
        {
            this.Log.LogMessage(MessageImportance.Normal, LogMessages.NoOptimizerEnabled);
        }

        var stopwatch = new Stopwatch();
        var lineCountChangeReporting = LineCountChangeReportingResolver.Resolve(sxoSettings);
        var updatingOptimizers = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentQueue<string>>(StringComparer.OrdinalIgnoreCase);
        var optimizationResults = xamlOptimizers.SelectAsync(async xamlOptimizer =>
        {
            try
            {
                stopwatch.Restart();
                var optimizationResult =
                    await xamlOptimizer.OptimizeAsync(xamlFileProvider.XamlFiles, xamlPlatformInfo, projectInfo);
                if (optimizationResult.IsSuccess && !this.AnalyzeOnly)
                {
                    this.Log.LogMessage(MessageImportance.Normal, LogMessages.ItemsOptimized, xamlOptimizer.GetType().Name, stopwatch.Elapsed);
                    await AddAdditionalFiles(optimizationResult.AdditionalFiles, newItems).ConfigureAwait(false);
                }
                else
                {
                    this.Log.LogMessage(MessageImportance.Normal, LogMessages.NothingToOptimize, xamlOptimizer.GetType().Name, stopwatch.Elapsed);
                }

                this.ReportDiagnostics(optimizationResult.XamlDiagnostics, xamlOptimizer);
                foreach (var xamlFileChange in optimizationResult.XamlFileChanges.Where(x => x.Action == XamlFileAction.Update))
                {
                    updatingOptimizers.GetOrAdd(xamlFileChange.File.Reference.Path, _ => new System.Collections.Concurrent.ConcurrentQueue<string>()).Enqueue(xamlOptimizer.GetType().Name);
                }

                return optimizationResult;
            }
            catch (AggregateException aggregateException)
            {
                this.AttachDebuggerIfRequested();

                throw new XamlOptimizerException(xamlOptimizer.GetType(), aggregateException, aggregateException.Flatten().InnerExceptions);
            }
            catch (Exception e)
            {
                this.AttachDebuggerIfRequested();

                throw new XamlOptimizerException(xamlOptimizer.GetType(), e, []);
            }
        }).Result;

        var applicationXamlTaskItems =
            new ApplicationXamlItems<List<TaskItemChanges>>(
                () => new List<TaskItemChanges>());

        var xamlFileChanges = new HashSet<XamlFileChange>(new XamlFileChangeIdentityEqualityComparer());
        foreach (var xamlFileChange in this.AnalyzeOnly ? Enumerable.Empty<XamlFileChange>() : optimizationResults.Reverse().SelectMany(x => x.XamlFileChanges))
        {
            xamlFileChanges.Add(xamlFileChange);
        }

        foreach (var xamlFileChange in xamlFileChanges)
        {
            switch (xamlFileChange.Action)
            {
                case XamlFileAction.None:
                    break;
                case XamlFileAction.Remove:
                    if (xamlFileChange.File.Reference is TaskItemFileReference taskItemFileReferenceToRemove)
                    {
                        var taskItems = GetTaskItems(xamlFileChange, applicationXamlTaskItems);
                        if (taskItems.HasValue)
                        {
                            taskItems.Add(new TaskItemChanges(null, taskItemFileReferenceToRemove.TaskItem));
                        }
                    }

                    break;
                case XamlFileAction.Update:
                    const string parentDirectory = "..";
                    var linkPath = GetLinkPath(xamlFileChange.File.Reference);
                    var optimizedPath = linkPath.Replace(parentDirectory, string.Empty).TrimStart('\\', '/');
                    var optimizedXamlFilePath = XamlWriter.Save(
                        xamlFileChange.File.Document,
                        stagingDirectory.FullName,
                        optimizedPath);
                    this.VerifyLineCount(
                        xamlFileChange.File.Reference.Path,
                        optimizedXamlFilePath,
                        lineCountChangeReporting,
                        updatingOptimizers.TryGetValue(xamlFileChange.File.Reference.Path, out var optimizerNames) ? optimizerNames.ToArray() : []);
                    if (xamlFileChange.File.Reference is TaskItemFileReference taskItemFileReference)
                    {
                        var oldTaskItem = taskItemFileReference.TaskItem;
                        var optimizedTaskItem = new TaskItem(optimizedXamlFilePath);
                        oldTaskItem.CopyMetadataTo(optimizedTaskItem);
                        optimizedTaskItem.SetMetadata(MetadataNames.Link, linkPath);
                        var taskItems = GetTaskItems(xamlFileChange, applicationXamlTaskItems);
                        if (taskItems.HasValue)
                        {
                            taskItems.Add(new TaskItemChanges(optimizedTaskItem, oldTaskItem));
                        }
                    }

                    break;
            }
        }

        this.ObsoletePages = applicationXamlTaskItems.PageItems.ToArray(changes => changes.RemoveTaskItem);
        this.OptimizedPages = applicationXamlTaskItems.PageItems.Select(x => x.IncludeTaskItem).WhereNotNull().ToArray();
        this.ObsoleteAvaloniaXaml = applicationXamlTaskItems.AvaloniaXamlItems.ToArray(changes => changes.RemoveTaskItem);
        this.OptimizedAvaloniaXaml = applicationXamlTaskItems.AvaloniaXamlItems.Select(x => x.IncludeTaskItem).WhereNotNull().ToArray();
        this.ObsoleteMauiXaml = applicationXamlTaskItems.MauiXamlItems.ToArray(changes => changes.RemoveTaskItem);
        this.OptimizedMauiXaml = applicationXamlTaskItems.MauiXamlItems.Select(x => x.IncludeTaskItem).WhereNotNull().ToArray();
        this.ObsoleteEmbeddedXamlResources = applicationXamlTaskItems.EmbeddedResourceItems.ToArray(changes => changes.RemoveTaskItem);
        this.OptimizedEmbeddedXamlResources = applicationXamlTaskItems.EmbeddedResourceItems.Select(x => x.IncludeTaskItem).WhereNotNull().ToArray();
        this.ObsoleteApplicationDefinitions = applicationXamlTaskItems.ApplicationDefinition.ToArray(changes => changes.RemoveTaskItem);
        this.OptimizedApplicationDefinitions = applicationXamlTaskItems.ApplicationDefinition.Select(x => x.IncludeTaskItem).WhereNotNull().ToArray();
        this.NewCompiles = newItems.CompileItems.ToArray();
        this.NewPages = newItems.PageItems.ToArray();
        this.NewAvaloniaXaml = newItems.AvaloniaXamlItems.ToArray();
        this.NewMauiXaml = newItems.MauiXamlItems.ToArray();
        this.NewEmbeddedResources = newItems.EmbeddedResourceItems.ToArray();
        this.NewAdditionalFiles = newItems.AdditionalFileItems.ToArray();
    }

    /// <summary>
    /// Removes the files in the staging directory that this build did not stage, such as the staged copy of a xaml file
    /// that was removed, moved or is no longer changed by any optimizer. The staged files are not removed up front, as
    /// that would give every build new timestamps and with them a markup compile, csc and ILC run.
    /// </summary>
    private void RemoveStaleStagedFiles(DirectoryInfo stagingDirectory)
    {
        stagingDirectory.Refresh();
        if (!stagingDirectory.Exists)
        {
            return;
        }

        var stagedFiles = new HashSet<string>(
            new[]
                {
                    this.OptimizedPages, this.OptimizedAvaloniaXaml, this.OptimizedMauiXaml, this.OptimizedEmbeddedXamlResources,
                    this.OptimizedApplicationDefinitions, this.NewPages, this.NewAvaloniaXaml, this.NewMauiXaml, this.NewEmbeddedResources,
                    this.NewCompiles, this.NewAdditionalFiles,
                }
                .SelectMany(x => x ?? [])
                .Select(x => Path.GetFullPath(x.ItemSpec)),
            StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var file in stagingDirectory.EnumerateFiles("*", SearchOption.AllDirectories).ToArray())
            {
                if (!stagedFiles.Contains(file.FullName))
                {
                    file.Delete();
                    this.Log.LogMessage(MessageImportance.Low, LogMessages.StaleStagedFileRemoved, file.FullName);
                }
            }

            foreach (var directory in stagingDirectory.EnumerateDirectories("*", SearchOption.AllDirectories).OrderByDescending(x => x.FullName.Length).ToArray())
            {
                if (!directory.EnumerateFileSystemInfos().Any())
                {
                    directory.Delete();
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Leftovers in the staging directory are not inputs of anything, as only the staged items are handed on.
            this.Log.LogMessage(MessageImportance.High, LogMessages.StagingDirectoryNotCleaned, stagingDirectory.FullName, e.Message);
        }
    }

    private void EvictOrphanedMarkupCompileOutput(DirectoryInfo stagingDirectory)
    {
        var obsoleteStagingDirectory = StagingDirectoryProvider.GetObsoleteDirectory(this.IntermediateOutputPath);
        if (string.Equals(
                obsoleteStagingDirectory.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                stagingDirectory.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            obsoleteStagingDirectory = null;
        }

        // Only the items the markup compiler consumes are tracked, as they are the ones it generates baml and code for.
        var stagedFilePaths = (this.OptimizedPages ?? [])
            .Concat(this.OptimizedApplicationDefinitions ?? [])
            .Concat(this.NewPages ?? [])
            .Select(x => x.ItemSpec);

        var stateFilePath = Path.Combine(this.IntermediateOutputPath, "sxo.filelist");
        this.MarkupCompileStateInvalidated =
            new MarkupCompileStateTracker(stateFilePath, this.ProjectDirectory, this.IntermediateOutputPath, this.Log)
                .Evict(stagedFilePaths, obsoleteStagingDirectory);
    }

    /// <summary>
    /// Reports when the staged xaml does not have the line count of its source. The markup compiler, the debugger and
    /// XAML Hot Reload report and find elements by their line in the source file, so an optimizer must keep every
    /// element on its line; the columns may change. A .sxos file can set "LineCountChange" to "Info" to report it as a
    /// message instead of a warning.
    /// </summary>
    private void VerifyLineCount(string sourcePath, string stagedPath, LineCountChangeReporting lineCountChangeReporting, IEnumerable<string> optimizerNames)
    {
        try
        {
            var sourceLineCount = LineCounter.Count(File.ReadAllText(sourcePath));
            var stagedLineCount = LineCounter.Count(File.ReadAllText(stagedPath));
            if (sourceLineCount == stagedLineCount)
            {
                return;
            }

            var names = string.Join(", ", optimizerNames.Distinct());
            if (lineCountChangeReporting == LineCountChangeReporting.Info)
            {
                this.Log.LogMessage(
                    null,
                    LogMessages.LineCountChangedCode,
                    null,
                    sourcePath,
                    0,
                    0,
                    0,
                    0,
                    MessageImportance.High,
                    LogMessages.LineCountChanged,
                    stagedLineCount,
                    sourceLineCount,
                    names);
                return;
            }

            this.Log.LogWarning(
                null,
                LogMessages.LineCountChangedCode,
                null,
                sourcePath,
                0,
                0,
                0,
                0,
                LogMessages.LineCountChanged,
                stagedLineCount,
                sourceLineCount,
                names);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The check is advisory: a file that cannot be read is reported by the build steps that need it.
        }
    }

    private void AttachDebuggerIfRequested()
    {
        if (this.DebugOnError)
        {
            Debugger.Launch();
        }
    }

    private void LogXamlOptimizerException(XamlOptimizerException xamlOptimizerException)
    {
        if (xamlOptimizerException.InnerExceptions.HasAny)
        {
            xamlOptimizerException.InnerExceptions.ForEach(this.LogException);
        }
    }

    private void LogException(Exception exception)
    {
        // A failing optimizer must not fail a design-time build either, so a design-time analysis logs it as a warning.
        if (this.AnalyzeOnly)
        {
            this.Log.LogWarningFromException(exception, true);
            return;
        }

        this.Log.LogErrorFromException(exception, true, true, null);
    }

    private void ReportDiagnostics(IReadOnlyCollection<XamlDiagnostic> xamlDiagnostics, IXamlOptimizer xamlOptimizer)
    {
        foreach (var xamlDiagnostic in xamlDiagnostics)
        {
            var diagnosticSeverity = DiagnosticSeverityResolver.Resolve(xamlDiagnostic.DiagnosticSeverity, this.TreatWarningsAsErrors, this.AnalyzeOnly);
            switch (diagnosticSeverity)
            {
                case DiagnosticSeverity.Info:
                    this.Log.LogMessage(
                        MessageImportance.Normal,
                        xamlDiagnostic.ToMessage());
                    break;
                case DiagnosticSeverity.Warning:
                    this.Log.LogWarning(
                        xamlOptimizer.GetType().Name,
                        xamlDiagnostic.Code,
                        string.Empty,
                        xamlDiagnostic.FilePath,
                        xamlDiagnostic.LineNumber,
                        xamlDiagnostic.ColumnNumber,
                        xamlDiagnostic.EndLineNumber,
                        xamlDiagnostic.EndColumnNumber,
                        xamlDiagnostic.Message,
                        xamlDiagnostic.MessageArguments);
                    break;
                case DiagnosticSeverity.Error:
                    this.Log.LogError(
                        xamlOptimizer.GetType().Name,
                        xamlDiagnostic.Code,
                        string.Empty,
                        xamlDiagnostic.FilePath,
                        xamlDiagnostic.LineNumber,
                        xamlDiagnostic.ColumnNumber,
                        xamlDiagnostic.EndLineNumber,
                        xamlDiagnostic.EndColumnNumber,
                        xamlDiagnostic.Message,
                        xamlDiagnostic.MessageArguments);
                    break;
            }
        }
    }
}