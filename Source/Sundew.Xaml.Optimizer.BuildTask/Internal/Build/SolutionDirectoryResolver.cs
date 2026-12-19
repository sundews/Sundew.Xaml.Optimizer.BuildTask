// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SolutionDirectoryResolver.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Internal.Build;

using System;
using System.IO;
using System.Linq;

/// <summary>
/// Resolves the solution directory handed to the optimizers.
/// </summary>
internal static class SolutionDirectoryResolver
{
    /// <summary>
    /// The value msbuild gives $(SolutionDir) when a project is built on its own rather than through a solution.
    /// </summary>
    public const string Undefined = "*Undefined*";

    private static readonly string[] SolutionFileExtensions = [".sln", ".slnx", ".slnf"];

    /// <summary>
    /// Resolves the solution directory.
    /// <para>
    /// $(SolutionDir) is empty or *Undefined* when a project is built on its own, and '*' is an illegal path character
    /// on .NET Framework, where new DirectoryInfo("*Undefined*") throws, which is the msbuild of Visual Studio. The
    /// nearest directory above the project that holds a solution file is used instead, as Visual Studio would set it,
    /// or else the project directory.
    /// </para>
    /// </summary>
    /// <param name="solutionDirectory">The solution directory msbuild passed, if any.</param>
    /// <param name="projectDirectory">The project directory.</param>
    /// <returns>The solution directory.</returns>
    public static string Resolve(string? solutionDirectory, string projectDirectory)
    {
        if (IsUsable(solutionDirectory))
        {
            return solutionDirectory!;
        }

        try
        {
            for (var directory = new DirectoryInfo(projectDirectory); directory != null; directory = directory.Parent)
            {
                if (directory.EnumerateFiles("*.sl*").Any(x => SolutionFileExtensions.Contains(x.Extension, StringComparer.OrdinalIgnoreCase)))
                {
                    return directory.FullName;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // An unreadable parent directory ends the search.
        }

        return projectDirectory;
    }

    private static bool IsUsable(string? path)
    {
        return !string.IsNullOrWhiteSpace(path)
               && !string.Equals(path, Undefined, StringComparison.OrdinalIgnoreCase)
               && path!.IndexOfAny(Path.GetInvalidPathChars()) < 0
               && path.IndexOfAny(['*', '?']) < 0;
    }
}
