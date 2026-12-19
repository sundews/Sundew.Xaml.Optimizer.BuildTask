// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DiagnosticSeverityResolverTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using AwesomeAssertions;
using Sundew.Xaml.Optimization;
using Sundew.Xaml.Optimizer.BuildTask.Internal.Build;
using TUnit.Core;

public class DiagnosticSeverityResolverTests
{
    [Test]
    [Arguments(DiagnosticSeverity.Info, false, DiagnosticSeverity.Info)]
    [Arguments(DiagnosticSeverity.Warning, false, DiagnosticSeverity.Warning)]
    [Arguments(DiagnosticSeverity.Warning, true, DiagnosticSeverity.Error)]
    [Arguments(DiagnosticSeverity.Error, false, DiagnosticSeverity.Error)]
    [Arguments(DiagnosticSeverity.Error, true, DiagnosticSeverity.Error)]
    public void Resolve_WhenBuilding_ThenWarningsBecomeErrorsOnlyWhenWarningsAreTreatedAsErrors(DiagnosticSeverity diagnosticSeverity, bool treatWarningsAsErrors, DiagnosticSeverity expectedResult)
    {
        var result = DiagnosticSeverityResolver.Resolve(diagnosticSeverity, treatWarningsAsErrors, false);

        result.Should().Be(expectedResult);
    }

    [Test]
    [Arguments(DiagnosticSeverity.Info, false, DiagnosticSeverity.Info)]
    [Arguments(DiagnosticSeverity.Warning, false, DiagnosticSeverity.Warning)]
    [Arguments(DiagnosticSeverity.Warning, true, DiagnosticSeverity.Warning)]
    [Arguments(DiagnosticSeverity.Error, false, DiagnosticSeverity.Warning)]
    [Arguments(DiagnosticSeverity.Error, true, DiagnosticSeverity.Warning)]
    public void Resolve_WhenAnalyzingOnly_ThenNothingIsLoggedAsAnError(DiagnosticSeverity diagnosticSeverity, bool treatWarningsAsErrors, DiagnosticSeverity expectedResult)
    {
        var result = DiagnosticSeverityResolver.Resolve(diagnosticSeverity, treatWarningsAsErrors, true);

        result.Should().Be(expectedResult);
    }
}
