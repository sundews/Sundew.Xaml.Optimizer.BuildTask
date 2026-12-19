// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LineCounter.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Internal;

/// <summary>
/// Counts the lines of a text, the way an editor numbers them.
/// </summary>
internal static class LineCounter
{
    private const char CarriageReturn = '\r';
    private const char LineFeed = '\n';

    /// <summary>
    /// Counts the lines of the text up to its last non-whitespace character.
    /// <para>
    /// A line feed, a carriage return and a carriage return followed by a line feed each end a line, as the staged xaml
    /// is written with line feeds while the source may use any of them. Whitespace at the end of the text is ignored,
    /// as no element can sit there, and the staged xaml does not keep the trailing line break of the source.
    /// </para>
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number of lines.</returns>
    public static int Count(string text)
    {
        var end = text.Length;
        while (end > 0 && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }

        if (end == 0)
        {
            return 0;
        }

        var lineCount = 1;
        for (var index = 0; index < end; index++)
        {
            var character = text[index];
            if (character == LineFeed)
            {
                lineCount++;
            }
            else if (character == CarriageReturn)
            {
                lineCount++;
                if (index + 1 < end && text[index + 1] == LineFeed)
                {
                    index++;
                }
            }
        }

        return lineCount;
    }
}
