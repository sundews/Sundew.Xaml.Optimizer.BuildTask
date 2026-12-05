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
/// <para>
/// The staged xaml is what the xaml compiler reads, so the line numbers it reports in errors and in the exceptions
/// thrown at runtime are the line numbers of the staged xaml. A start tag therefore keeps its number of lines,
/// whichever attributes an optimizer added or removed.
/// </para>
/// </summary>
internal sealed class ElementFormatting
{
    private const string SingleSpace = " ";
    private const char Space = ' ';
    private const char Tab = '\t';
    private const char DoubleQuote = '"';
    private const char Ampersand = '&';
    private const char LessThan = '<';
    private const int NotFound = -1;
    private readonly IReadOnlyList<AttributeFormatting> attributeFormattings;
    private readonly string? tagEndWhitespace;

    private ElementFormatting(IReadOnlyList<AttributeFormatting> attributeFormattings, string? tagEndWhitespace)
    {
        this.attributeFormattings = attributeFormattings;
        this.tagEndWhitespace = tagEndWhitespace;
    }

    /// <summary>
    /// Normalizes a value text as an xml parser does, which replaces each whitespace character within an attribute
    /// value by a single space.
    /// </summary>
    /// <param name="value">The value text.</param>
    /// <returns>The normalized value.</returns>
    public static string NormalizeValue(string value)
    {
        return value.Replace(XamlWriter.LineEnding[0], Space).Replace(Tab, Space);
    }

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

        var attributeFormattings = new List<AttributeFormatting>();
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
            var rawValue = GetRawValue(xamlSourceText, attributeLineInfo);
            var valueLineEndings = rawValue != null ? CountLineEndings(rawValue) : 0;
            previous = new Position(
                attributeLineInfo.LineNumber,
                attributeLineInfo.LinePosition,
                true,
                valueLineEndings > 0);
            attributeFormattings.Add(new AttributeFormatting(
                attribute.Name,
                separator,
                valueLineEndings > 0 ? rawValue : null,
                valueLineEndings));

            // A value that spans lines has to be remembered too, both to write it back as it was and because
            // removing the attribute would otherwise take its line endings with it.
            if (separator != SingleSpace || valueLineEndings > 0)
            {
                hasPreservableFormatting = true;
            }
        }

        var tagEndWhitespace = GetTagEndWhitespace(xamlSourceText, elementLineInfo);
        if (!hasPreservableFormatting && tagEndWhitespace == null)
        {
            return null;
        }

        return new ElementFormatting(attributeFormattings, tagEndWhitespace);
    }

    /// <summary>
    /// Gets the separator to write before each of the specified attributes.
    /// <para>
    /// An attribute an optimizer added was not in the original xaml, so it gets the default single space and extends
    /// the line it was added to. The line endings of an attribute an optimizer removed, those within its value
    /// included, are carried over to what follows it, which moves up to the line and the indentation the removed
    /// attribute occupied. Either way the start tag keeps its number of lines.
    /// </para>
    /// </summary>
    /// <param name="attributes">The attributes, in the order they are written.</param>
    /// <param name="isEmptyElement"><c>true</c> if the element is written as self closing rather than with content.</param>
    /// <param name="tagEndSeparator">The whitespace to write before the tag end, which takes the place of the space
    /// before the tag end of a self closing element and is inserted before the tag end of an element with content, or
    /// <c>null</c> to leave the tag end as it is.</param>
    /// <param name="rawValues">The value text to write verbatim for each attribute whose value an optimizer left
    /// alone, or <c>null</c> to write the value as it stands in the document.</param>
    /// <returns>The separators, in the order of the attributes, where <c>null</c> means a single space.</returns>
    public IReadOnlyList<string?> GetAttributeSeparators(
        IReadOnlyList<XAttribute> attributes,
        bool isEmptyElement,
        out string? tagEndSeparator,
        out IReadOnlyList<string?> rawValues)
    {
        var separators = new string?[attributes.Count];
        var values = new string?[attributes.Count];
        rawValues = values;
        var names = new HashSet<XName>();
        foreach (var attribute in attributes)
        {
            names.Add(attribute.Name);
        }

        var nextOriginalIndex = 0;
        for (var index = 0; index < attributes.Count; index++)
        {
            var originalIndex = this.IndexOf(attributes[index].Name);
            if (originalIndex == NotFound)
            {
                continue;
            }

            var removedLineEndings = this.CountRemovedLineEndings(
                names,
                nextOriginalIndex,
                originalIndex,
                out var removedIndentation);
            var attributeFormatting = this.attributeFormattings[originalIndex];
            separators[index] = Combine(
                removedLineEndings,
                removedIndentation,
                attributeFormatting.Separator);
            values[index] = GetRawValue(attributeFormatting, attributes[index]);
            nextOriginalIndex = originalIndex + 1;
        }

        // The tag end takes the place of the last removed attribute, so that it is indented as that attribute was
        // rather than ending up at the start of the line.
        var trailingLineEndings = this.CountRemovedLineEndings(
            names,
            nextOriginalIndex,
            this.attributeFormattings.Count,
            out var trailingIndentation);
        var whitespace = this.GetTagEndWhitespace(isEmptyElement);
        tagEndSeparator = trailingLineEndings > 0
            ? Combine(
                trailingLineEndings,
                trailingIndentation,
                whitespace ?? (isEmptyElement ? SingleSpace : string.Empty))
            : whitespace;
        return separators;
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

    /// <summary>
    /// Gets the value text to write verbatim, which is the text the value had in the original xaml, as long as no
    /// optimizer changed the value and the text can be written back into a double quoted attribute as it is.
    /// </summary>
    /// <param name="attributeFormatting">The attribute formatting.</param>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The value text or <c>null</c> to write the value as it stands in the document.</returns>
    private static string? GetRawValue(AttributeFormatting attributeFormatting, XAttribute attribute)
    {
        var rawValue = attributeFormatting.RawValue;
        if (rawValue == null
            || rawValue.IndexOf(DoubleQuote) > NotFound
            || rawValue.IndexOf(Ampersand) > NotFound
            || rawValue.IndexOf(LessThan) > NotFound)
        {
            return null;
        }

        return NormalizeValue(rawValue) == attribute.Value ? rawValue : null;
    }

    private static string? GetRawValue(XamlSourceText? xamlSourceText, IXmlLineInfo attributeLineInfo)
    {
        return xamlSourceText?.TryGetRawValue(attributeLineInfo.LineNumber, attributeLineInfo.LinePosition);
    }

    /// <summary>
    /// Gets the whitespace that preceded the tag end in the original xaml, as long as it differs from what the
    /// <see cref="XmlWriter"/> writes by itself, which is a single space before a self closing tag end and nothing at
    /// all before the tag end of an element with content.
    /// </summary>
    /// <param name="xamlSourceText">The original xaml.</param>
    /// <param name="elementLineInfo">The line info of the element.</param>
    /// <returns>The whitespace or <c>null</c> if there is none worth keeping.</returns>
    private static string? GetTagEndWhitespace(XamlSourceText? xamlSourceText, IXmlLineInfo elementLineInfo)
    {
        var tagEnd = xamlSourceText?.TryGetTagEnd(elementLineInfo.LineNumber, elementLineInfo.LinePosition);
        if (!tagEnd.HasValue)
        {
            return null;
        }

        var whitespace = tagEnd.Value.Whitespace;
        if (tagEnd.Value.IsSelfClosing ? whitespace == SingleSpace : whitespace.Length == 0)
        {
            return null;
        }

        return whitespace;
    }

    /// <summary>
    /// Combines the line endings of the attributes an optimizer removed with the separator of what follows them, so
    /// that the line endings are kept, while what follows takes the indentation of the line it moves up to.
    /// </summary>
    /// <param name="removedLineEndings">The number of line endings of the removed attributes.</param>
    /// <param name="removedIndentation">The indentation of the last removed attribute.</param>
    /// <param name="separator">The separator of what follows the removed attributes.</param>
    /// <returns>The combined separator.</returns>
    private static string Combine(int removedLineEndings, string removedIndentation, string separator)
    {
        if (removedLineEndings == 0)
        {
            return separator;
        }

        var separatorLineEndings = CountLineEndings(separator);
        var indentation = separatorLineEndings > 0
            ? Indentation(separator)
            : removedIndentation.Length > 0 ? removedIndentation : separator;
        return Repeat(XamlWriter.LineEnding, removedLineEndings + separatorLineEndings) + indentation;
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

    private static int CountLineEndings(string text)
    {
        var count = 0;
        foreach (var character in text)
        {
            if (character == XamlWriter.LineEnding[0])
            {
                count++;
            }
        }

        return count;
    }

    private static string Indentation(string separator)
    {
        return separator.Substring(separator.LastIndexOf(XamlWriter.LineEnding[0]) + 1);
    }

    private string? GetTagEndWhitespace(bool isEmptyElement)
    {
        if (isEmptyElement)
        {
            // The space before a self closing tag end is written by the xml writer, so it can be replaced by the
            // original whitespace, down to none at all.
            return this.tagEndWhitespace;
        }

        // The tag end of an element with content has no space before it to replace, so whitespace is inserted before
        // it instead and there is nothing to do when the original had none.
        return this.tagEndWhitespace?.Length > 0 ? this.tagEndWhitespace : null;
    }

    private int IndexOf(XName name)
    {
        for (var index = 0; index < this.attributeFormattings.Count; index++)
        {
            if (this.attributeFormattings[index].Name == name)
            {
                return index;
            }
        }

        return NotFound;
    }

    private int CountRemovedLineEndings(ICollection<XName> names, int startIndex, int endIndex, out string indentation)
    {
        var lineEndings = 0;
        indentation = string.Empty;
        for (var index = startIndex; index < endIndex; index++)
        {
            var attributeFormatting = this.attributeFormattings[index];
            if (names.Contains(attributeFormatting.Name))
            {
                continue;
            }

            var separatorLineEndings = CountLineEndings(attributeFormatting.Separator);
            lineEndings += separatorLineEndings + attributeFormatting.ValueLineEndings;
            if (separatorLineEndings > 0)
            {
                indentation = Indentation(attributeFormatting.Separator);
            }
        }

        return lineEndings;
    }

    private readonly struct AttributeFormatting
    {
        public AttributeFormatting(XName name, string separator, string? rawValue, int valueLineEndings)
        {
            this.Name = name;
            this.Separator = separator;
            this.RawValue = rawValue;
            this.ValueLineEndings = valueLineEndings;
        }

        public XName Name { get; }

        public string Separator { get; }

        public string? RawValue { get; }

        public int ValueLineEndings { get; }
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
