// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlWriter.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Xaml;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Sundew.Base;
using Sundew.Xaml.Optimizer.BuildTask.Internal;

/// <summary>
/// Optimizer for xaml files, which optimizes the use of merge resource dictionaries.
/// </summary>
public static class XamlWriter
{
    /// <summary>
    /// The line ending used by the staged xaml.
    /// <see cref="XDocument"/> normalizes all line endings to a line feed while parsing, as the xml specification
    /// requires, so the line endings of the original file cannot be recovered from the document. The staged xaml is
    /// compiler input rather than source, so it is written with line feeds throughout instead.
    /// </summary>
    public const string LineEnding = "\n";

    private const string SingleSpace = " ";

    /// <summary>
    /// Captures the formatting of the start tags in the original xaml, so that <see cref="Save"/> can reapply it.
    /// <para>
    /// The whitespace within a start tag is not part of the xml document, so it is lost while parsing and has to be
    /// captured from the original xaml. Call this right after parsing, before any optimizer changes the document.
    /// </para>
    /// </summary>
    /// <param name="xDocument">The x document, which must be parsed with <see cref="LoadOptions.SetLineInfo"/>.</param>
    /// <param name="text">The text the document was parsed from.</param>
    public static void PreserveFormatting(XDocument xDocument, string text)
    {
        var xamlSourceText = new XamlSourceText(text);
        foreach (var element in xDocument.Descendants())
        {
            var elementFormatting = ElementFormatting.Capture(element, xamlSourceText);
            if (elementFormatting != null)
            {
                element.AddAnnotation(elementFormatting);
            }
        }

        xDocument.AddAnnotation(new SourceTexts(xDocument));
    }

    /// <summary>
    /// Optimizes the xaml.
    /// </summary>
    /// <param name="xDocument">The x document.</param>
    /// <param name="sxoDirectory">The sxo directory.</param>
    /// <param name="inputIdentity">The input identity.</param>
    /// <returns>
    /// The output file path.
    /// </returns>
    public static string Save(XDocument xDocument, string sxoDirectory, string inputIdentity)
    {
        var outputPath = Path.Combine(sxoDirectory, inputIdentity);
        var directory = Path.GetDirectoryName(outputPath);
        if (directory.HasValue)
        {
            Directory.CreateDirectory(directory);
        }

        var xmlWriterSettings = new XmlWriterSettings
        {
            OmitXmlDeclaration = xDocument.Declaration == null,
            NewLineChars = LineEnding,
            NewLineHandling = NewLineHandling.None,
            ConformanceLevel = xDocument.Declaration == null ? ConformanceLevel.Fragment : ConformanceLevel.Document,
            Indent = true,
            CloseOutput = true,
            Encoding = new UTF8Encoding(false),
        };

        // The xaml is rendered in memory first and only written if it differs from what is staged already, so that an
        // unchanged staged file keeps its timestamp and the markup compiler and csc see no change.
        var memoryStream = new MemoryStream();
        using (var streamWriter = new StreamWriter(memoryStream, new UTF8Encoding(false)))
        using (var separatorTextWriter = new SeparatorTextWriter(streamWriter))
        using (var formattingPreservingXmlWriter = new FormattingPreservingXmlWriter(xDocument, separatorTextWriter, xmlWriterSettings))
        using (var xmlWriter = XmlWriter.Create(formattingPreservingXmlWriter, xmlWriterSettings))
        {
            xDocument.Save(xmlWriter);
            xmlWriter.Flush();
        }

        FileHelper.WriteAllBytesIfChanged(outputPath, memoryStream.ToArray());
        return outputPath;
    }

    /// <summary>
    /// A text writer that replaces the single space an <see cref="XmlWriter"/> writes before an attribute name, or
    /// before the tag end of an empty element, by the whitespace found in the original xaml, and that inserts the
    /// whitespace found before the tag end of an element with content.
    /// <para>
    /// The whitespace cannot be written through the <see cref="XmlWriter"/> api, so it is applied on its way to the
    /// file. If the next character turns out not to be the expected one, the whitespace is discarded, leaving the
    /// default formatting rather than whitespace in the wrong place.
    /// </para>
    /// </summary>
    private sealed class SeparatorTextWriter : TextWriter
    {
        private const char Space = ' ';
        private const char TagEnd = '>';
        private readonly TextWriter textWriter;
        private string? pendingSeparator;
        private string? pendingTagEndWhitespace;

        public SeparatorTextWriter(TextWriter textWriter)
        {
            this.textWriter = textWriter;
        }

        public override Encoding Encoding => this.textWriter.Encoding;

        /// <summary>
        /// Gets or sets a value indicating whether an attribute is being written, which holds back the whitespace to
        /// insert before the tag end until the start tag is about to end.
        /// </summary>
        public bool IsWritingAttribute { get; set; }

        public void ReplaceNextSpace(string separator)
        {
            this.pendingSeparator = separator;
        }

        public void InsertBeforeTagEnd(string whitespace)
        {
            this.pendingTagEndWhitespace = whitespace;
        }

        public override void Write(char value)
        {
            if (this.TryReplace(value == Space, out var separator))
            {
                this.textWriter.Write(separator);
                return;
            }

            if (this.TryInsert(value == TagEnd, out var whitespace))
            {
                this.textWriter.Write(whitespace);
            }

            this.textWriter.Write(value);
        }

        public override void Write(string? value)
        {
            if (this.TryReplace(value != null && value.Length > 0 && value[0] == Space, out var separator))
            {
                this.textWriter.Write(separator);
                this.textWriter.Write(value!.Substring(1));
                return;
            }

            if (this.TryInsert(value != null && value.Length > 0 && value[0] == TagEnd, out var whitespace))
            {
                this.textWriter.Write(whitespace);
            }

            this.textWriter.Write(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            this.Write(new string(buffer, index, count));
        }

        public override void Flush()
        {
            this.pendingSeparator = null;
            this.pendingTagEndWhitespace = null;
            this.textWriter.Flush();
        }

        private bool TryReplace(bool startsWithSpace, out string separator)
        {
            separator = string.Empty;
            if (this.pendingSeparator == null)
            {
                return false;
            }

            separator = this.pendingSeparator;
            this.pendingSeparator = null;
            return startsWithSpace;
        }

        private bool TryInsert(bool startsWithTagEnd, out string whitespace)
        {
            whitespace = string.Empty;
            if (this.pendingTagEndWhitespace == null || this.IsWritingAttribute)
            {
                return false;
            }

            whitespace = this.pendingTagEndWhitespace;
            this.pendingTagEndWhitespace = null;
            return startsWithTagEnd;
        }
    }

    /// <summary>
    /// An xml writer that reapplies the formatting captured by <see cref="PreserveFormatting"/>.
    /// <para>
    /// The elements are written in document order, so they are matched to the document by walking it in the same
    /// order. If the order ever diverges, the formatting is left alone for the rest of the document.
    /// </para>
    /// </summary>
    private sealed class FormattingPreservingXmlWriter : XmlTextWriter
    {
        private readonly SeparatorTextWriter separatorTextWriter;
        private readonly IEnumerator<XElement> elements;
        private readonly Stack<string?> tagEndSeparators = new();
        private readonly SourceTexts? sourceTexts;
        private IReadOnlyList<string?> attributeSeparators = Array.Empty<string?>();
        private IReadOnlyList<string?> attributeRawValues = Array.Empty<string?>();
        private string? pendingRawValue;
        private int attributeIndex;
        private bool isDesynchronized;
        private bool isWritingAttribute;

        public FormattingPreservingXmlWriter(XDocument xDocument, SeparatorTextWriter separatorTextWriter, XmlWriterSettings xmlWriterSettings)
            : base(separatorTextWriter)
        {
            this.separatorTextWriter = separatorTextWriter;
            this.elements = xDocument.Descendants().GetEnumerator();
            this.sourceTexts = xDocument.Annotation<SourceTexts>();
            this.Settings = xmlWriterSettings;
        }

        public override XmlWriterSettings Settings { get; }

        public override void WriteStartDocument()
        {
            if (!this.Settings.OmitXmlDeclaration)
            {
                base.WriteStartDocument();
            }
        }

        public override void WriteEndDocument()
        {
            if (!this.Settings.OmitXmlDeclaration)
            {
                base.WriteEndDocument();
            }
        }

        public override void WriteStartElement(string? prefix, string localName, string? ns)
        {
            base.WriteStartElement(prefix, localName, ns);
            var startedElement = this.MoveToNextElement(localName);
            var elementFormatting = startedElement != null
                ? startedElement.Annotation<ElementFormatting>() ?? ElementFormatting.Capture(startedElement, null)
                : null;
            var isEmptyElement = startedElement is { IsEmpty: true };
            var tagEndSeparator = default(string);
            var rawValues = default(IReadOnlyList<string?>);
            this.attributeSeparators = elementFormatting != null
                ? elementFormatting.GetAttributeSeparators(
                    startedElement!.Attributes().ToImmutableArray(),
                    isEmptyElement,
                    out tagEndSeparator,
                    out rawValues)
                : Array.Empty<string?>();
            this.attributeRawValues = rawValues ?? Array.Empty<string?>();
            this.attributeIndex = 0;

            // The tag end of an empty element is written by the end element as " />", so the separator replaces that
            // space, while the tag end of an element with content is written once the content starts, right after
            // the last attribute, so the separator is inserted before it.
            this.tagEndSeparators.Push(isEmptyElement ? tagEndSeparator : null);
            if (!isEmptyElement && !string.IsNullOrEmpty(tagEndSeparator))
            {
                this.separatorTextWriter.InsertBeforeTagEnd(tagEndSeparator!);
            }
        }

        public override void WriteStartAttribute(string? prefix, string localName, string? ns)
        {
            if (this.attributeIndex < this.attributeSeparators.Count)
            {
                var separator = this.attributeSeparators[this.attributeIndex];
                if (separator != null && separator != SingleSpace)
                {
                    this.separatorTextWriter.ReplaceNextSpace(separator);
                }
            }

            this.pendingRawValue = this.attributeIndex < this.attributeRawValues.Count
                ? this.attributeRawValues[this.attributeIndex]
                : null;
            this.attributeIndex++;
            this.isWritingAttribute = true;
            this.separatorTextWriter.IsWritingAttribute = true;
            base.WriteStartAttribute(prefix, localName, ns);
        }

        public override void WriteString(string? text)
        {
            // The xml parser replaced the whitespace within the value by single spaces, so a value that spanned lines
            // is written back as it was, which keeps both the line count and the columns of what follows it.
            if (this.pendingRawValue != null && text != null && ElementFormatting.NormalizeValue(this.pendingRawValue) == text)
            {
                this.WriteRaw(this.pendingRawValue);
                this.pendingRawValue = null;
                return;
            }

            // A line break in text an optimizer added would add a line, so it is written as a character reference,
            // which the xaml compiler reads as the same text. Text from the source keeps its line breaks, as they are
            // lines of the source, and so does whitespace, which an optimizer adds to keep the line count.
            if (!this.isWritingAttribute && this.sourceTexts != null && text != null && this.sourceTexts.IsAddedMultiLineText(text))
            {
                this.WriteWithCharacterReferencesForLineBreaks(text);
                return;
            }

            base.WriteString(text);
        }

        public override void WriteEndAttribute()
        {
            this.pendingRawValue = null;
            base.WriteEndAttribute();
            this.isWritingAttribute = false;
            this.separatorTextWriter.IsWritingAttribute = false;
        }

        public override void WriteEndElement()
        {
            var tagEndSeparator = this.PopElement();
            if (tagEndSeparator != null)
            {
                this.separatorTextWriter.ReplaceNextSpace(tagEndSeparator);
            }

            base.WriteEndElement();
        }

        public override void WriteFullEndElement()
        {
            this.PopElement();
            base.WriteFullEndElement();
        }

        private void WriteWithCharacterReferencesForLineBreaks(string text)
        {
            var start = 0;
            for (var index = 0; index < text.Length; index++)
            {
                var character = text[index];
                if (character is '\n' or '\r')
                {
                    base.WriteString(text.Substring(start, index - start));
                    this.WriteCharEntity(character);
                    start = index + 1;
                }
            }

            base.WriteString(text.Substring(start));
        }

        private XElement? MoveToNextElement(string localName)
        {
            if (this.isDesynchronized)
            {
                return null;
            }

            if (!this.elements.MoveNext())
            {
                this.isDesynchronized = true;
                return null;
            }

            var nextElement = this.elements.Current;
            if (nextElement.Name.LocalName != localName)
            {
                this.isDesynchronized = true;
                return null;
            }

            return nextElement;
        }

        private string? PopElement()
        {
            var tagEndSeparator = this.tagEndSeparators.Count > 0 ? this.tagEndSeparators.Pop() : null;
            this.attributeSeparators = Array.Empty<string?>();
            this.attributeRawValues = Array.Empty<string?>();
            this.pendingRawValue = null;
            return tagEndSeparator;
        }
    }

    /// <summary>
    /// The text of the source xaml that spans lines, captured by <see cref="PreserveFormatting"/>, which tells the text
    /// an optimizer added apart from the text of the source.
    /// </summary>
    private sealed class SourceTexts
    {
        private readonly HashSet<string> multiLineTexts;

        public SourceTexts(XDocument xDocument)
        {
            this.multiLineTexts = new HashSet<string>(
                xDocument.DescendantNodes().OfType<XText>().Select(x => x.Value).Where(IsMultiLineText),
                StringComparer.Ordinal);
        }

        public bool IsAddedMultiLineText(string text)
        {
            return IsMultiLineText(text) && !this.multiLineTexts.Contains(text);
        }

        private static bool IsMultiLineText(string text)
        {
            return text.IndexOfAny(['\n', '\r']) >= 0 && !string.IsNullOrWhiteSpace(text);
        }
    }
}
