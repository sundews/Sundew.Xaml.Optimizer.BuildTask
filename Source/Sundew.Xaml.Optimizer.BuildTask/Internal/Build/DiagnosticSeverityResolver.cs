// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DiagnosticSeverityResolver.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Internal.Build;

using Sundew.Xaml.Optimization;

/// <summary>
/// Resolves the severity with which an optimizer diagnostic is logged.
/// </summary>
internal static class DiagnosticSeverityResolver
{
    /// <summary>
    /// Resolves the severity with which a diagnostic is logged.
    /// <para>
    /// In a build, warnings become errors when warnings are treated as errors. In a design-time analysis, an error
    /// would fail the design-time build, which degrades IntelliSense, so errors are logged as warnings and warnings
    /// are not promoted. The following build reports them with their own severity.
    /// </para>
    /// </summary>
    /// <param name="diagnosticSeverity">The severity the optimizer reported.</param>
    /// <param name="treatWarningsAsErrors">A value indicating whether warnings are treated as errors.</param>
    /// <param name="analyzeOnly">A value indicating whether this is a design-time analysis.</param>
    /// <returns>The severity to log with.</returns>
    public static DiagnosticSeverity Resolve(DiagnosticSeverity diagnosticSeverity, bool treatWarningsAsErrors, bool analyzeOnly)
    {
        if (analyzeOnly)
        {
            return diagnosticSeverity == DiagnosticSeverity.Error ? DiagnosticSeverity.Warning : diagnosticSeverity;
        }

        return diagnosticSeverity == DiagnosticSeverity.Warning && treatWarningsAsErrors ? DiagnosticSeverity.Error : diagnosticSeverity;
    }
}
