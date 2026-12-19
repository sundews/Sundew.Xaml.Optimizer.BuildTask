// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LineCountChangeReportingResolver.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Internal.Build;

using System.Collections.Generic;
using System.Linq;
using Sundew.Xaml.Optimizer.BuildTask.Settings;

/// <summary>
/// Resolves how a change to the line count of an optimized xaml file is reported, from all the settings files found.
/// </summary>
internal static class LineCountChangeReportingResolver
{
    /// <summary>
    /// Resolves the reporting. A warning is reported unless a settings file asks for info and none asks for a warning, so
    /// that one settings file cannot silence the warning another one asks for.
    /// </summary>
    /// <param name="sxoSettings">The sxo settings.</param>
    /// <returns>The line count change reporting.</returns>
    public static LineCountChangeReporting Resolve(IEnumerable<SxoSettings> sxoSettings)
    {
        var lineCountChanges = sxoSettings.Select(x => x.LineCountChange).ToArray();
        return lineCountChanges.Contains(LineCountChangeReporting.Info) && !lineCountChanges.Contains(LineCountChangeReporting.Warning)
            ? LineCountChangeReporting.Info
            : LineCountChangeReporting.Warning;
    }
}
