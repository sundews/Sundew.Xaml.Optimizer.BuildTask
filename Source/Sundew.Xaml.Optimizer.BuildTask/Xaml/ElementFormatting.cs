// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ElementFormatting.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Xaml;

using System.Collections.Generic;
using System.Text;
using System.Xml;
using System.Xml.Linq;

/// <summary>
/// The formatting of a start tag in the original xaml.
/// <para>
/// Xml does not consider the whitespace within a start tag to be part of the document, so <see cref="XDocument"/>
/// discards it while parsing and an <see cref="XmlWriter"/> separates attributes by a single space. The formatting is
/// therefore captured from the original xaml before the optimizers run and reapplied while saving.
/// </para>
/// </summary>
internal sealed class ElementFormatting
{
    private const string SingleSpace = " ";
    private readonly Dictionary<XName, string> attributeSeparators;

    private ElementFormatting(
        Dictionary<XName, string> attributeSeparators,
        string? addedAttributeSeparator,
        string? selfClosingSeparator)
    {
        this.attributeSeparators = attributeSeparators;
        this.AddedAttributeSeparator = addedAttributeSeparator;
        this.SelfClosingSeparator = selfClosingSeparator;
    }

    /// <summary>
    /// Gets the separator to use for attributes that were not in the original xaml, or <c>null</c> if the original
    /// attributes were all on the same line as the element name.
    /// </summary>
    public string? AddedAttributeSeparator { get; }

    /// <summary>
    /// Gets the whitespace preceding the tag end of an originally self closing element, or <c>null</c> if the element
    /// was not self closing or was closed by a single space.
    /// </summary>
    public string? SelfClosingSeparator { get; }

    /// <summary>
    /// Captures the formatting of the specified element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="xamlSourceText">The original xaml, or <c>null</c> when it is unavailable, in which case the
    /// formatting is reconstructed from the line info alone and indentation becomes spaces.</param>
    /// <returns>The formatting or <c>null</c> if the element had no formatting worth preserving.</returns>
    public static ElementFormatting? Capture(XElement element, XamlSourceText? xamlSourceText)
    {
        var elementLineInfo = (IXmlLineInfo)element;
        if (!elementLineInfo.HasLineInfo())
        {
            return null;
        }

        var attributeSeparators = new Dictionary<XName, string>();
        var addedAttributeSeparator = default(string);
        var hasPreservableFormatting = false;
        var previous = new Position(elementLineInfo.LineNumber, elementLineInfo.LinePosition, false, false);
        foreach (var attribute in element.Attributes())
        {
            var attributeLineInfo = (IXmlLineInfo)attribute;
            if (!attributeLineInfo.HasLineInfo())
            {
                continue;
            }

            var separator = GetAttributeSeparator(
                xamlSourceText,
                previous,
                attributeLineInfo.LineNumber,
                attributeLineInfo.LinePosition);
            previous = new Position(
                attributeLineInfo.LineNumber,
                attributeLineInfo.LinePosition,
                true,
                attribute.Value.IndexOf(XamlWriter.LineEnding[0]) > -1);
            attributeSeparators[attribute.Name] = separator;
            if (separator != SingleSpace)
            {
                hasPreservableFormatting = true;
            }

            if (separator.IndexOf(XamlWriter.LineEnding[0]) > -1)
            {
                addedAttributeSeparator = separator;
            }
        }

        var selfClosingSeparator = GetSelfClosingSeparator(xamlSourceText, elementLineInfo);
        if (!hasPreservableFormatting && selfClosingSeparator == null)
        {
            return null;
        }

        return new ElementFormatting(attributeSeparators, addedAttributeSeparator, selfClosingSeparator);
    }

    /// <summary>
    /// Gets the separator that preceded the specified attribute in the original xaml.
    /// </summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>The separator or <c>null</c> if the attribute was not in the original xaml.</returns>
    public string? TryGetAttributeSeparator(XName name)
    {
        return this.attributeSeparators.TryGetValue(name, out var separator) ? separator : null;
    }

    private static string GetAttributeSeparator(
        XamlSourceText? xamlSourceText,
        Position previous,
        int lineNumber,
        int linePosition)
    {
        var separator = xamlSourceText?.TryGetWhitespaceBetween(
            previous.LineNumber,
            previous.LinePosition,
            previous.IsAttribute,
            lineNumber,
            linePosition);
        if (!string.IsNullOrEmpty(separator))
        {
            return separator!;
        }

        // Without the original xaml only the columns are known, not the characters that filled them, so the
        // indentation becomes spaces. A later line may also be the result of a multi line attribute value, in which
        // case the value already contains the line endings.
        if (lineNumber > previous.LineNumber && !previous.HasMultiLineValue)
        {
            return Repeat(XamlWriter.LineEnding, lineNumber - previous.LineNumber) + new string(' ', linePosition - 1);
        }

        return SingleSpace;
    }

    private static string? GetSelfClosingSeparator(XamlSourceText? xamlSourceText, IXmlLineInfo elementLineInfo)
    {
        var tagEnd = xamlSourceText?.TryGetTagEnd(elementLineInfo.LineNumber, elementLineInfo.LinePosition);
        if (tagEnd.HasValue && tagEnd.Value.IsSelfClosing && tagEnd.Value.Whitespace != SingleSpace)
        {
            return tagEnd.Value.Whitespace;
        }

        return null;
    }

    private static string Repeat(string text, int count)
    {
        if (count < 2)
        {
            return text;
        }

        var stringBuilder = new StringBuilder(text.Length * count);
        for (var index = 0; index < count; index++)
        {
            stringBuilder.Append(text);
        }

        return stringBuilder.ToString();
    }

    private readonly struct Position
    {
        public Position(int lineNumber, int linePosition, bool isAttribute, bool hasMultiLineValue)
        {
            this.LineNumber = lineNumber;
            this.LinePosition = linePosition;
            this.IsAttribute = isAttribute;
            this.HasMultiLineValue = hasMultiLineValue;
        }

        public int LineNumber { get; }

        public int LinePosition { get; }

        public bool IsAttribute { get; }

        public bool HasMultiLineValue { get; }
    }
}
