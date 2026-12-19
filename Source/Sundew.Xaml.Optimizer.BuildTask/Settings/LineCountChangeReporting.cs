// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LineCountChangeReporting.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Settings;

/// <summary>
/// How a change to the line count of an optimized xaml file is reported (SXO0001).
/// </summary>
public enum LineCountChangeReporting
{
    /// <summary>The change is reported as a warning.</summary>
    Warning,

    /// <summary>The change is reported as an informational message.</summary>
    Info,
}
