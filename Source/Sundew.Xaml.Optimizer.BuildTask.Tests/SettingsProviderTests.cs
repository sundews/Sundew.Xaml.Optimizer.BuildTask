// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SettingsProviderTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.Collections.Generic;
using System.IO;
using AwesomeAssertions;
using Sundew.Xaml.Optimizer.BuildTask.Settings;
using TUnit.Core;

public class SettingsProviderTests
{
    [Test]
    public void GetSettings_WhenNoSettingsFileExists_ThenNoSettingsAreReturned()
    {
        using var testDirectory = new TestDirectory();
        var projectDirectory = Path.Combine(testDirectory.ProjectDirectory, "A", "B", "C", "D", "App");
        Directory.CreateDirectory(projectDirectory);

        var result = new SettingsProvider(new Reporter()).GetSettings(projectDirectory);

        result.Should().BeEmpty();
    }

    [Test]
    [Arguments("{ \"IsEnabled\": true, \"Optimizers\": [] }", null)]
    [Arguments("{ \"IsEnabled\": true, \"Optimizers\": [], \"LineCountChange\": \"Info\" }", LineCountChangeReporting.Info)]
    [Arguments("{ \"IsEnabled\": true, \"Optimizers\": [], \"LineCountChange\": \"warning\" }", LineCountChangeReporting.Warning)]
    public void GetSettings_ThenLineCountChangeIsRead(string json, LineCountChangeReporting? expectedResult)
    {
        using var testDirectory = new TestDirectory();
        testDirectory.CreateFile(Path.Combine("sxo", "settings.sxos"), json);

        var result = new SettingsProvider(new Reporter()).GetSettings(testDirectory.ProjectDirectory);

        result.Should().ContainSingle().Which.LineCountChange.Should().Be(expectedResult);
    }

    private sealed class Reporter : ISettingsProviderReporter
    {
        public void FoundSettings(IEnumerable<FileInfo> path)
        {
        }
    }
}
