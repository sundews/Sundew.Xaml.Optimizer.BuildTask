// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlOptimizerTaskTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.IO;
using AwesomeAssertions;
using Microsoft.Build.Utilities;
using TUnit.Core;

public class XamlOptimizerTaskTests
{
    [Test]
    public void Execute_WhenAnOptimizerFailsInABuild_ThenAnErrorIsLoggedAndTheTaskFails()
    {
        using var testDirectory = new TestDirectory();
        var buildEngine = new StubBuildEngine();
        var testee = CreateTask(testDirectory, buildEngine, false);

        var result = testee.Execute();

        result.Should().BeFalse();
        buildEngine.Errors.Should().NotBeEmpty();
    }

    [Test]
    public void Execute_WhenAnOptimizerFailsInADesignTimeAnalysis_ThenAWarningIsLoggedAndTheTaskSucceeds()
    {
        using var testDirectory = new TestDirectory();
        var buildEngine = new StubBuildEngine();
        var testee = CreateTask(testDirectory, buildEngine, true);

        var result = testee.Execute();

        result.Should().BeTrue();
        buildEngine.Errors.Should().BeEmpty();
        buildEngine.Warnings.Should().NotBeEmpty();
    }

    private static XamlOptimizerTask CreateTask(TestDirectory testDirectory, StubBuildEngine buildEngine, bool analyzeOnly)
    {
        // The optimizer assembly does not exist, so loading it throws, as a broken optimizer would.
        var missingOptimizer = new TaskItem(Path.Combine(testDirectory.ProjectDirectory, "Missing.Optimizer.dll"));
        missingOptimizer.SetMetadata("DesignTimeAnalysis", "true");
        return new XamlOptimizerTask
        {
            BuildEngine = buildEngine,
            AnalyzeOnly = analyzeOnly,
            TreatWarningsAsErrors = true,
            UseWPF = true,
            Optimizers = [missingOptimizer],
            ReferencePaths = [],
            PackageReferences = [],
            Compiles = [],
            ProjectDirectory = testDirectory.ProjectDirectory,
            AssemblyName = "App",
            RootNamespace = "App",
            IntermediateOutputPath = testDirectory.IntermediateOutputPath,
            BaseIntermediateOutputPath = testDirectory.BaseIntermediateOutputPath,
            ApplicationDefinitions = [],
            AvaloniaXaml = [],
            MauiXaml = [],
            Pages = [],
            EmbeddedXamlResources = [],
        };
    }
}
