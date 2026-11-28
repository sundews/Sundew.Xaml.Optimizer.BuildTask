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
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Sundew.Base;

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

        using (var streamWriter = new StreamWriter(outputPath))
        using (var separatorTextWriter = new SeparatorTextWriter(streamWriter))
        using (var formattingPreservingXmlWriter = new FormattingPreservingXmlWriter(xDocument, separatorTextWriter, xmlWriterSettings))
        using (var xmlWriter = XmlWriter.Create(formattingPreservingXmlWriter, xmlWriterSettings))
        {
            xDocument.Save(xmlWriter);
            xmlWriter.Flush();
        }

        return outputPath;
    }

    /// <summary>
    /// A text writer that replaces the single space an <see cref="XmlWriter"/> writes before an attribute name, or
    /// before the tag end of an empty element, by the whitespace found in the original xaml.
    /// <para>
    /// The space cannot be suppressed through the <see cref="XmlWriter"/> api, so it is replaced on its way to the
    /// file. If the next character turns out not to be the expected space, the separator is discarded, leaving the
    /// default formatting rather than whitespace in the wrong place.
    /// </para>
    /// </summary>
    private sealed class SeparatorTextWriter : TextWriter
    {
        private const char Space = ' ';
        private readonly TextWriter textWriter;
        private string? pendingSeparator;

        public SeparatorTextWriter(TextWriter textWriter)
        {
            this.textWriter = textWriter;
        }

        public override Encoding Encoding => this.textWriter.Encoding;

        public void ReplaceNextSpace(string separator)
        {
            this.pendingSeparator = separator;
        }

        public override void Write(char value)
        {
            if (this.TryReplace(value == Space, out var separator))
            {
                this.textWriter.Write(separator);
                return;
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

            this.textWriter.Write(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            this.Write(new string(buffer, index, count));
        }

        public override void Flush()
        {
            this.pendingSeparator = null;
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
        private readonly Stack<XElement?> elementStack = new();
        private ElementFormatting? elementFormatting;
        private IReadOnlyList<XAttribute> attributes = Array.Empty<XAttribute>();
        private int attributeIndex;
        private bool isDesynchronized;

        public FormattingPreservingXmlWriter(XDocument xDocument, SeparatorTextWriter separatorTextWriter, XmlWriterSettings xmlWriterSettings)
            : base(separatorTextWriter)
        {
            this.separatorTextWriter = separatorTextWriter;
            this.elements = xDocument.Descendants().GetEnumerator();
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
            this.elementFormatting = startedElement != null
                ? startedElement.Annotation<ElementFormatting>() ?? ElementFormatting.Capture(startedElement, null)
                : null;
            this.attributes = this.elementFormatting != null ? startedElement!.Attributes().ToImmutableArray() : Array.Empty<XAttribute>();
            this.attributeIndex = 0;
            this.elementStack.Push(startedElement);
        }

        public override void WriteStartAttribute(string? prefix, string localName, string? ns)
        {
            if (this.elementFormatting != null && this.attributeIndex < this.attributes.Count)
            {
                var separator = this.elementFormatting.TryGetAttributeSeparator(this.attributes[this.attributeIndex].Name)
                                ?? this.elementFormatting.AddedAttributeSeparator;
                if (separator != null && separator != SingleSpace)
                {
                    this.separatorTextWriter.ReplaceNextSpace(separator);
                }
            }

            this.attributeIndex++;
            base.WriteStartAttribute(prefix, localName, ns);
        }

        public override void WriteEndElement()
        {
            var endedElement = this.PopElement();
            if (endedElement != null && endedElement.IsEmpty)
            {
                var selfClosingSeparator = endedElement.Annotation<ElementFormatting>()?.SelfClosingSeparator;
                if (selfClosingSeparator != null)
                {
                    this.separatorTextWriter.ReplaceNextSpace(selfClosingSeparator);
                }
            }

            base.WriteEndElement();
        }

        public override void WriteFullEndElement()
        {
            this.PopElement();
            base.WriteFullEndElement();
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

        private XElement? PopElement()
        {
            var poppedElement = this.elementStack.Count > 0 ? this.elementStack.Pop() : null;
            this.elementFormatting = null;
            this.attributes = Array.Empty<XAttribute>();
            return poppedElement;
        }
    }
}
