// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SolutionDirectoryResolverTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.IO;
using AwesomeAssertions;
using Sundew.Xaml.Optimizer.BuildTask.Internal.Build;
using TUnit.Core;

public class SolutionDirectoryResolverTests
{
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("*Undefined*")]
    public void Resolve_WhenTheSolutionDirectoryIsUndefined_ThenTheNearestDirectoryWithASolutionFileIsUsed(string? solutionDirectory)
    {
        using var testDirectory = new TestDirectory();
        testDirectory.CreateFile("All.slnx", "<Solution />");
        var projectDirectory = Path.Combine(testDirectory.ProjectDirectory, "Source", "App");
        Directory.CreateDirectory(projectDirectory);

        var result = SolutionDirectoryResolver.Resolve(solutionDirectory, projectDirectory);

        result.TrimEnd(Path.DirectorySeparatorChar).Should().Be(testDirectory.ProjectDirectory.TrimEnd(Path.DirectorySeparatorChar));
    }

    [Test]
    public void Resolve_WhenTheSolutionDirectoryIsDefined_ThenItIsUsed()
    {
        using var testDirectory = new TestDirectory();

        var result = SolutionDirectoryResolver.Resolve(testDirectory.ProjectDirectory, Path.Combine(testDirectory.ProjectDirectory, "App"));

        result.Should().Be(testDirectory.ProjectDirectory);
    }
}
