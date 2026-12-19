// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LineCounterTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using AwesomeAssertions;
using Sundew.Xaml.Optimizer.BuildTask.Internal;
using TUnit.Core;

public class LineCounterTests
{
    [Test]
    [Arguments("", 0)]
    [Arguments("  \r\n ", 0)]
    [Arguments("<A />", 1)]
    [Arguments("<A>\n<B />\n</A>", 3)]
    [Arguments("<A>\r\n<B />\r\n</A>", 3)]
    [Arguments("<A>\r<B />\r</A>", 3)]
    [Arguments("<A>\r\n\r\n</A>", 3)]
    public void Count_ThenEachKindOfLineBreakEndsOneLine(string text, int expectedResult)
    {
        var result = LineCounter.Count(text);

        result.Should().Be(expectedResult);
    }

    [Test]
    public void Count_WhenOnlyTheTrailingLineBreaksDiffer_ThenTheCountsAreEqual()
    {
        var source = "<A>\r\n  <B />\r\n</A>\r\n\r\n";
        var staged = "<A>\n  <B><B.C>x</B.C></B>\n</A>";

        var result = LineCounter.Count(staged);

        result.Should().Be(LineCounter.Count(source));
    }

    [Test]
    public void Count_WhenAnOptimizerAddsALine_ThenTheCountsDiffer()
    {
        var source = "<A>\n  <B />\n</A>";
        var staged = "<A>\n  <B>\n    <B.C>x</B.C>\n  </B>\n</A>";

        var result = LineCounter.Count(staged);

        result.Should().NotBe(LineCounter.Count(source));
    }
}
