// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlFileProvider.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Xaml;

using System.Collections.Generic;
using System.Threading.Tasks;
using System.Xml.Linq;
using Sundew.Xaml.Optimization;
using Sundew.Xaml.Optimization.Xml;
using Sundew.Xaml.Optimizer.BuildTask.Internal;
using Sundew.Xaml.Optimizer.BuildTask.Internal.Build;

/// <summary>Provides efficient loading of XDocuments.</summary>
/// <seealso cref="Sundew.Xaml.Optimization.Xml.IXamlFileProvider" />
public class XamlFileProvider : IXamlFileProvider
{
    /// <summary>Initializes a new instance of the <see cref="XamlFileProvider"/> class.</summary>
    /// <param name="xamlFiles">The file references.</param>
    /// <param name="maxParallelization">The max parallelization.</param>
    public XamlFileProvider(IReadOnlyList<XamlFile> xamlFiles, int maxParallelization)
    {
        this.XamlFiles = new XamlFiles(xamlFiles, maxParallelization);
    }

    /// <summary>Gets the file references.</summary>
    /// <value>The file references.</value>
    public XamlFiles XamlFiles { get; }

    /// <summary>
    /// Load the xaml file.
    /// </summary>
    /// <param name="fileReference">The file reference.</param>
    /// <returns>An async task with the xaml file.</returns>
    public Task<XamlFile> LoadAsync(IFileReference fileReference)
    {
        return InternalLoadAsync(fileReference);
    }

    /// <summary>
    /// Load the xaml file.
    /// </summary>
    /// <param name="fileReference">The file reference.</param>
    /// <returns>An async task with the xaml file.</returns>
    internal static async Task<XamlFile> InternalLoadAsync(IFileReference fileReference)
    {
        var text = await FileHelper.ReadAllTextAsync(fileReference.Path);
        var xDocument = XDocument.Parse(
            text,
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);
        XamlWriter.PreserveFormatting(xDocument, text);
        return new XamlFile(
            xDocument,
            fileReference,
            XamlWriter.LineEnding);
    }

    /// <summary>
    /// Load the xaml file.
    /// </summary>
    /// <param name="taskItemFileReference">The file reference.</param>
    /// <returns>An async task with the xaml file.</returns>
    internal static async Task<TaskItemXamlFile> InternalLoadAsync(TaskItemFileReference taskItemFileReference)
    {
        var text = await FileHelper.ReadAllTextAsync(taskItemFileReference.Path);
        var xDocument = XDocument.Parse(
            text,
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);
        XamlWriter.PreserveFormatting(xDocument, text);
        return new TaskItemXamlFile(
            xDocument,
            taskItemFileReference,
            XamlWriter.LineEnding,
            taskItemFileReference.TaskItem);
    }
}