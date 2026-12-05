// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlSourceText.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Xaml;

using System.Collections.Generic;

/// <summary>
/// Provides access to the text a xaml file was parsed from, by the line and position reported by
/// <see cref="System.Xml.IXmlLineInfo"/>.
/// </summary>
internal sealed class XamlSourceText
{
    private const char LineFeed = '\n';
    private const char CarriageReturn = '\r';
    private const char Space = ' ';
    private const char Tab = '\t';
    private const char TagEnd = '>';
    private const char Slash = '/';
    private const char EqualsSign = '=';
    private const char DoubleQuote = '"';
    private const char SingleQuote = '\'';
    private const int NotFound = -1;
    private readonly string text;
    private readonly int[] lineStarts;

    public XamlSourceText(string text)
    {
        this.text = text;
        this.lineStarts = GetLineStarts(text);
    }

    /// <summary>
    /// Gets the whitespace between the end of the element name or attribute at the previous position and the
    /// specified position.
    /// </summary>
    /// <param name="previousLineNumber">The one based line number of the element name or previous attribute.</param>
    /// <param name="previousLinePosition">The one based line position of the element name or previous attribute.</param>
    /// <param name="isPreviousAnAttribute"><c>true</c> if the previous position is an attribute rather than the element name.</param>
    /// <param name="lineNumber">The one based line number of the attribute.</param>
    /// <param name="linePosition">The one based line position of the attribute.</param>
    /// <returns>The whitespace or <c>null</c> if the positions could not be matched to the text.</returns>
    public string? TryGetWhitespaceBetween(
        int previousLineNumber,
        int previousLinePosition,
        bool isPreviousAnAttribute,
        int lineNumber,
        int linePosition)
    {
        if (!this.TryGetOffset(previousLineNumber, previousLinePosition, out var previousOffset)
            || !this.TryGetOffset(lineNumber, linePosition, out var offset))
        {
            return null;
        }

        var previousEnd = isPreviousAnAttribute ? this.TryGetAttributeEnd(previousOffset) : this.GetNameEnd(previousOffset);
        if (previousEnd == NotFound || previousEnd > offset)
        {
            return null;
        }

        for (var index = previousEnd; index < offset; index++)
        {
            if (!IsWhitespace(this.text[index]))
            {
                return null;
            }
        }

        return NormalizeLineEndings(this.text.Substring(previousEnd, offset - previousEnd));
    }

    /// <summary>
    /// Gets the text of the value of the attribute at the specified position, as it stands in the original xaml.
    /// <para>
    /// Xml replaces the whitespace within an attribute value by single spaces while parsing, so the text of a value
    /// that spans lines cannot be recovered from the document either.
    /// </para>
    /// </summary>
    /// <param name="lineNumber">The one based line number of the attribute.</param>
    /// <param name="linePosition">The one based line position of the attribute.</param>
    /// <returns>The value text or <c>null</c> if the attribute could not be found.</returns>
    public string? TryGetRawValue(int lineNumber, int linePosition)
    {
        if (!this.TryGetOffset(lineNumber, linePosition, out var offset)
            || !this.TryGetAttributeValue(offset, out var valueStart, out var valueEnd))
        {
            return null;
        }

        return NormalizeLineEndings(this.text.Substring(valueStart, valueEnd - valueStart));
    }

    /// <summary>
    /// Gets the end of the tag that starts at the specified position.
    /// </summary>
    /// <param name="lineNumber">The one based line number of the element name.</param>
    /// <param name="linePosition">The one based line position of the element name.</param>
    /// <returns>The whitespace preceding the tag end and whether the tag is self closing, or <c>null</c> if the tag end could not be found.</returns>
    public (string Whitespace, bool IsSelfClosing)? TryGetTagEnd(int lineNumber, int linePosition)
    {
        if (!this.TryGetOffset(lineNumber, linePosition, out var offset))
        {
            return null;
        }

        var quote = default(char);
        while (offset < this.text.Length)
        {
            var character = this.text[offset];
            if (quote != default(char))
            {
                if (character == quote)
                {
                    quote = default;
                }
            }
            else if (character == DoubleQuote || character == SingleQuote)
            {
                quote = character;
            }
            else if (character == TagEnd)
            {
                break;
            }

            offset++;
        }

        if (offset >= this.text.Length)
        {
            return null;
        }

        var isSelfClosing = offset > 0 && this.text[offset - 1] == Slash;
        var whitespaceEnd = isSelfClosing ? offset - 1 : offset;
        var whitespaceStart = whitespaceEnd;
        while (whitespaceStart > 0 && IsWhitespace(this.text[whitespaceStart - 1]))
        {
            whitespaceStart--;
        }

        return (NormalizeLineEndings(this.text.Substring(whitespaceStart, whitespaceEnd - whitespaceStart)), isSelfClosing);
    }

    private static int[] GetLineStarts(string text)
    {
        var lineStarts = new List<int> { 0 };
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == LineFeed)
            {
                lineStarts.Add(index + 1);
            }
        }

        return lineStarts.ToArray();
    }

    private static bool IsWhitespace(char character)
    {
        return character == Space || character == Tab || character == LineFeed || character == CarriageReturn;
    }

    private static string NormalizeLineEndings(string text)
    {
        return text.IndexOf(CarriageReturn) < 0 ? text : text.Replace("\r\n", XamlWriter.LineEnding).Replace(CarriageReturn, LineFeed);
    }

    private int GetNameEnd(int offset)
    {
        while (offset < this.text.Length)
        {
            var character = this.text[offset];
            if (IsWhitespace(character) || character == EqualsSign || character == TagEnd || character == Slash)
            {
                break;
            }

            offset++;
        }

        return offset;
    }

    private int TryGetAttributeEnd(int offset)
    {
        return this.TryGetAttributeValue(offset, out _, out var valueEnd) ? valueEnd + 1 : NotFound;
    }

    private bool TryGetAttributeValue(int offset, out int valueStart, out int valueEnd)
    {
        valueStart = NotFound;
        valueEnd = NotFound;
        offset = this.GetNameEnd(offset);
        offset = this.SkipWhitespace(offset);
        if (offset >= this.text.Length || this.text[offset] != EqualsSign)
        {
            return false;
        }

        offset = this.SkipWhitespace(offset + 1);
        if (offset >= this.text.Length || (this.text[offset] != DoubleQuote && this.text[offset] != SingleQuote))
        {
            return false;
        }

        var quote = this.text[offset++];
        valueStart = offset;
        while (offset < this.text.Length && this.text[offset] != quote)
        {
            offset++;
        }

        if (offset >= this.text.Length)
        {
            return false;
        }

        valueEnd = offset;
        return true;
    }

    private int SkipWhitespace(int offset)
    {
        while (offset < this.text.Length && IsWhitespace(this.text[offset]))
        {
            offset++;
        }

        return offset;
    }

    private bool TryGetOffset(int lineNumber, int linePosition, out int offset)
    {
        offset = 0;
        if (lineNumber < 1 || lineNumber > this.lineStarts.Length || linePosition < 1)
        {
            return false;
        }

        offset = this.lineStarts[lineNumber - 1] + linePosition - 1;
        return offset <= this.text.Length;
    }
}
