// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LineCountChangeReportingResolverTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.Linq;
using AwesomeAssertions;
using Sundew.Xaml.Optimizer.BuildTask.Internal.Build;
using Sundew.Xaml.Optimizer.BuildTask.Settings;
using TUnit.Core;

public class LineCountChangeReportingResolverTests
{
    [Test]
    [Arguments(new string[0], LineCountChangeReporting.Warning)]
    [Arguments(new[] { "" }, LineCountChangeReporting.Warning)]
    [Arguments(new[] { "Info" }, LineCountChangeReporting.Info)]
    [Arguments(new[] { "Info", "" }, LineCountChangeReporting.Info)]
    [Arguments(new[] { "Warning" }, LineCountChangeReporting.Warning)]
    [Arguments(new[] { "Info", "Warning" }, LineCountChangeReporting.Warning)]
    public void Resolve_ThenAWarningIsReportedUnlessOnlyInfoIsAskedFor(string[] lineCountChanges, LineCountChangeReporting expectedResult)
    {
        var sxoSettings = lineCountChanges
            .Select(x => new SxoSettings(true, [], x.Length == 0 ? null : (LineCountChangeReporting)System.Enum.Parse(typeof(LineCountChangeReporting), x)))
            .ToArray();

        var result = LineCountChangeReportingResolver.Resolve(sxoSettings);

        result.Should().Be(expectedResult);
    }
}
