// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlWriterTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using AwesomeAssertions;
using Sundew.Xaml.Optimizer.BuildTask.Internal;
using Sundew.Xaml.Optimizer.BuildTask.Xaml;
using TUnit.Core;

public class XamlWriterTests
{
    private const string SingleLineRoot = """
                                          <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">{0}  <SolidColorBrush x:Key="B" Color="Red" />{0}</ResourceDictionary>
                                          """;

    private const string MultiLineRoot = """
                                         <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"{0}                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">{0}  <SolidColorBrush x:Key="B" Color="Red" />{0}</ResourceDictionary>
                                         """;

    private const string AlignedView =
        """
        <UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                     x:Class="Test.View">
            <Grid Margin="8">
                <Grid.RowDefinitions>
                    <RowDefinition Height="*" />
                    <RowDefinition Height="Auto" />
                </Grid.RowDefinitions>

                <TextBlock Grid.Row="0"
                           TextAlignment="Center" Text="Error"
                           Margin="0,0,0,8" />

                <Button Grid.Row="1" MinWidth="70"  Padding="4"
                        Content="Close"/>
            </Grid>
        </UserControl>
        """;

    private const string MultiLineValueView = "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">\n    <TextBlock Text=\"first\nsecond\"\n               Padding=\"4\"\n               Margin=\"8\" />\n</UserControl>";

    private const string TabbedView = "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"\n\t\t\txmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n\t\t\tx:Class=\"Test.View\">\n\t<Grid />\n</UserControl>";

    /// <summary>
    /// <see cref="XDocument"/> normalizes all line endings to a line feed while parsing, so the line endings of the
    /// original file cannot be recovered. The staged xaml therefore has to use line feeds throughout rather than a mix
    /// of the two, which is what happened while the root attribute line breaks were written separately.
    /// </summary>
    [Test]
    [Arguments("single line root, CRLF source", SingleLineRoot, "\r\n")]
    [Arguments("single line root, LF source", SingleLineRoot, "\n")]
    [Arguments("multi line root attributes, CRLF source", MultiLineRoot, "\r\n")]
    [Arguments("multi line root attributes, LF source", MultiLineRoot, "\n")]
    public async Task Save_ThenTheStagedXamlUsesLineFeedsThroughout(string name, string template, string sourceLineEnding)
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile(name + ".xaml", string.Format(template, sourceLineEnding));
        var xDocument = XDocument.Parse(
            await FileHelper.ReadAllTextAsync(sourcePath),
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, name + ".staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().NotContain("\r");
        Regex.IsMatch(staged, "(?<!\r)\n").Should().BeTrue();
    }

    [Test]
    [Arguments(SingleLineRoot)]
    [Arguments(MultiLineRoot)]
    public async Task Save_ThenTheStagedXamlRemainsValid(string template)
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("Source.xaml", string.Format(template, "\r\n"));
        var xDocument = XDocument.Parse(
            await FileHelper.ReadAllTextAsync(sourcePath),
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = XDocument.Parse(File.ReadAllText(stagedPath));
        staged.Root.Should().NotBeNull();
        staged.Root!.Name.LocalName.Should().Be("ResourceDictionary");
        staged.ToString().Should().Contain("SolidColorBrush");
    }

    [Test]
    public async Task Save_WhenTheStagedPathIsNested_ThenTheDirectoriesAreCreated()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("Source.xaml", string.Format(SingleLineRoot, "\n"));
        var xDocument = XDocument.Parse(
            await FileHelper.ReadAllTextAsync(sourcePath),
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, @"AAA\BBB\CCC\Staged.xaml");

        File.Exists(stagedPath).Should().BeTrue();
    }

    [Test]
    public async Task Save_WhenTheStagedXamlIsUnchanged_ThenTheStagedFileKeepsItsTimestamp()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("Source.xaml", string.Format(SingleLineRoot, "\n"));
        var xDocument = XDocument.Parse(
            await FileHelper.ReadAllTextAsync(sourcePath),
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");
        var past = new System.DateTime(2020, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(stagedPath, past);

        XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.GetLastWriteTimeUtc(stagedPath).Should().Be(past);
    }

    [Test]
    public void LineEnding_ThenItIsALineFeed()
    {
        XamlWriter.LineEnding.Should().Be("\n");
    }

    [Test]
    [Arguments(AlignedView)]
    [Arguments(TabbedView)]
    [Arguments(MultiLineValueView)]
    public async Task Save_WhenTheDocumentIsUnchanged_ThenTheStagedXamlIsIdenticalToTheSource(string source)
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", source);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.ReadAllText(stagedPath).Should().Be(text.Replace("\r\n", XamlWriter.LineEnding));
    }

    /// <summary>
    /// An attribute an optimizer added has no formatting of its own, so it is separated by a single space and extends
    /// the line it is added to. A line of its own would shift every line below it, and the xaml compiler reports the
    /// line numbers of the staged xaml in its errors and in the exceptions thrown at runtime.
    /// </summary>
    [Test]
    public async Task Save_WhenTheDocumentIsOptimized_ThenOnlyTheOptimizedPartsChange()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var sx = XNamespace.Get("http://sundew.dev/xaml");
        xDocument.Root!.SetAttributeValue(XNamespace.Xmlns + "sx", sx.NamespaceName);
        xDocument.Root!.Element(XName.Get("Grid", xDocument.Root.Name.NamespaceName))!.Name = sx + "Grid";

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var expected = text.Replace("\r\n", XamlWriter.LineEnding)
            .Replace("x:Class=\"Test.View\">", "x:Class=\"Test.View\" xmlns:sx=\"http://sundew.dev/xaml\">")
            .Replace("<Grid Margin=\"8\">", "<sx:Grid Margin=\"8\">")
            .Replace("</Grid>", "</sx:Grid>");
        File.ReadAllText(stagedPath).Should().Be(expected);
    }

    /// <summary>
    /// An optimizer inserts a namespace declaration among the existing attributes by replacing all of them, which
    /// leaves the replaced attributes without line info, so the formatting is looked up by attribute name rather than
    /// by position.
    /// </summary>
    [Test]
    public async Task Save_WhenANamespaceIsInsertedBetweenTheAttributes_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var attributes = xDocument.Root!.Attributes().ToList();
        attributes.Insert(1, new XAttribute(XNamespace.Xmlns + "sx", "http://sundew.dev/xaml"));
        xDocument.Root!.ReplaceAttributes(attributes);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        var expected = text.Replace("\r\n", XamlWriter.LineEnding)
            .Replace(
                "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"",
                "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:sx=\"http://sundew.dev/xaml\"");
        staged.Should().Be(expected);
        staged.Split(XamlWriter.LineEnding).Length.Should().Be(text.Replace("\r\n", XamlWriter.LineEnding).Split(XamlWriter.LineEnding).Length);
    }

    /// <summary>
    /// An optimizer that removes an attribute occupying a line of its own leaves the line empty, so that the lines
    /// below it keep their line numbers.
    /// </summary>
    [Test]
    public async Task Save_WhenAnAttributeOnALineOfItsOwnIsRemoved_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var presentation = xDocument.Root!.Name.Namespace;
        var textBlock = xDocument.Root!.Element(presentation + "Grid")!.Element(presentation + "TextBlock")!;
        textBlock.Attribute("TextAlignment")!.Remove();
        textBlock.Attribute("Margin")!.Remove();

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain(Lines(
            "        <TextBlock Grid.Row=\"0\"",
            "                   Text=\"Error\"",
            "                   />"));
        staged.Split(XamlWriter.LineEnding).Length.Should().Be(text.Replace("\r\n", XamlWriter.LineEnding).Split(XamlWriter.LineEnding).Length);
    }

    /// <summary>
    /// The line endings within a value are lost while parsing just as the whitespace within a start tag is, so they
    /// are carried over too when an optimizer removes the attribute that held them.
    /// </summary>
    [Test]
    public async Task Save_WhenAnAttributeWithAMultiLineValueIsRemoved_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", MultiLineValueView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var textBlock = xDocument.Root!.Elements().First();
        textBlock.Attribute("Text")!.Remove();

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain(Lines(
            "    <TextBlock",
            string.Empty,
            "               Padding=\"4\""));
        staged.Split(XamlWriter.LineEnding).Length.Should().Be(text.Replace("\r\n", XamlWriter.LineEnding).Split(XamlWriter.LineEnding).Length);
    }

    /// <summary>
    /// A value an optimizer changed is no longer the value the original xaml held, so it is written as it now stands,
    /// which is the one case where a start tag does not keep its number of lines.
    /// </summary>
    [Test]
    public async Task Save_WhenAMultiLineValueIsChanged_ThenTheNewValueIsWritten()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", MultiLineValueView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var textBlock = xDocument.Root!.Elements().First();
        textBlock.SetAttributeValue("Text", "{Binding ErrorMessage}");

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.ReadAllText(stagedPath).Should().Contain("<TextBlock Text=\"{Binding ErrorMessage}\"");
    }

    [Test]
    public async Task Save_WhenAStartTagContainsTrailingWhitespace_ThenItIsPreserved()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile(
            "View.xaml",
            "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">\n    <Button Content=\"Close\" \n            Padding=\"4\" />\n</UserControl>");
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.ReadAllText(stagedPath).Should().Be(text.Replace("\r\n", XamlWriter.LineEnding));
    }

    /// <summary>
    /// The tag end of an element with content follows the last attribute directly, so the whitespace before it is
    /// inserted rather than taking the place of a space the xml writer would have written.
    /// </summary>
    [Test]
    public async Task Save_WhenTheTagEndOfAnElementWithContentIsOnALineOfItsOwn_ThenItIsPreserved()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", Lines(
            "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">",
            "    <Grid Margin=\"8\"",
            "          >",
            "        <TextBlock Text=\"Error\" />",
            "    </Grid>",
            "</UserControl>"));
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.ReadAllText(stagedPath).Should().Be(text.Replace("\r\n", XamlWriter.LineEnding));
    }

    /// <summary>
    /// An element with content whose attributes were all removed has no attribute left to carry their line endings,
    /// so they are carried over to the tag end instead.
    /// </summary>
    [Test]
    public async Task Save_WhenEveryAttributeOfAnElementWithContentIsRemoved_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", Lines(
            "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">",
            "    <Grid Margin=\"8\"",
            "          Tag=\"Removed\">",
            "        <TextBlock Text=\"Error\" />",
            "    </Grid>",
            "</UserControl>"));
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var grid = xDocument.Root!.Elements().First();
        grid.Attribute("Margin")!.Remove();
        grid.Attribute("Tag")!.Remove();

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain(Lines(
            "    <Grid",
            "          >"));
        staged.Split(XamlWriter.LineEnding).Length.Should().Be(text.Replace("\r\n", XamlWriter.LineEnding).Split(XamlWriter.LineEnding).Length);
    }

    [Test]
    public async Task Save_WhenAnElementWasSelfClosedWithoutASpace_ThenNoSpaceIsAdded()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain("Content=\"Close\"/>");
        staged.Should().Contain("<RowDefinition Height=\"*\" />");
    }

    /// <summary>
    /// The formatting is reconstructed from the line info when the original xaml is unavailable, which is the case for
    /// documents an optimizer parsed itself. The columns are then known, but the characters that filled them are not,
    /// so the indentation becomes spaces.
    /// </summary>
    [Test]
    public async Task Save_WhenTheFormattingWasNotPreserved_ThenTheAttributeLinesAreStillKept()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", TabbedView);
        var xDocument = XDocument.Parse(
            await FileHelper.ReadAllTextAsync(sourcePath),
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        File.ReadAllText(stagedPath).Should().Contain("\n   x:Class=\"Test.View\">");
    }

    /// <summary>
    /// A line break in text an optimizer adds is written as a character reference, so that the text does not add a
    /// line, while the xaml compiler reads the same text.
    /// </summary>
    [Test]
    public async Task Save_WhenAnOptimizerAddsTextWithALineBreak_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var presentation = xDocument.Root!.Name.Namespace;
        var button = xDocument.Root!.Element(presentation + "Grid")!.Element(presentation + "Button")!;
        button.Attribute("Content")!.Remove();
        button.Add("first\r\nsecond");

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain("first&#xD;&#xA;second</Button>");
        LineCounter.Count(staged).Should().Be(LineCounter.Count(text));
        XDocument.Parse(staged).Descendants(presentation + "Button").Single().Value.Should().Be("first\r\nsecond");
    }

    /// <summary>
    /// Text of the source that spans lines keeps its line breaks, also when an optimizer moves it, as they are lines
    /// of the source.
    /// </summary>
    [Test]
    public async Task Save_WhenTextOfTheSourceSpansLines_ThenItsLineBreaksAreKept()
    {
        using var testDirectory = new TestDirectory();
        var source = "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">\n    <TextBlock xml:space=\"preserve\">first\nsecond</TextBlock>\n</UserControl>";
        var sourcePath = testDirectory.CreateFile("View.xaml", source);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var textBlock = xDocument.Root!.Elements().Single();
        textBlock.ReplaceWith(new XElement(textBlock.Name.Namespace + "Run", textBlock.Attributes(), textBlock.Value));

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain("<Run xml:space=\"preserve\">first\nsecond</Run>");
        LineCounter.Count(staged).Should().Be(LineCounter.Count(text));
    }

    /// <summary>
    /// An optimizer that replaces an element spanning lines by a shorter one adds the missing line breaks as whitespace,
    /// which is written as it is.
    /// </summary>
    [Test]
    public async Task Save_WhenAnOptimizerPadsAShorterElementWithLineBreaks_ThenTheLineCountIsUnchanged()
    {
        using var testDirectory = new TestDirectory();
        var sourcePath = testDirectory.CreateFile("View.xaml", AlignedView);
        var text = await FileHelper.ReadAllTextAsync(sourcePath);
        var xDocument = Parse(text);
        var presentation = xDocument.Root!.Name.Namespace;
        var textBlock = xDocument.Root!.Element(presentation + "Grid")!.Element(presentation + "TextBlock")!;
        textBlock.ReplaceWith(new XElement(presentation + "TextBlock", new XAttribute("Text", "Error")), new XText("\n\n"));

        var stagedPath = XamlWriter.Save(xDocument, testDirectory.ProjectDirectory, "Staged.xaml");

        var staged = File.ReadAllText(stagedPath);
        staged.Should().Contain("<TextBlock Text=\"Error\" />\n\n\n");
        LineCounter.Count(staged).Should().Be(LineCounter.Count(text));
    }

    private static string Lines(params string[] lines)
    {
        return string.Join(XamlWriter.LineEnding, lines);
    }

    private static XDocument Parse(string text)
    {
        var xDocument = XDocument.Parse(
            text,
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);
        XamlWriter.PreserveFormatting(xDocument, text);
        return xDocument;
    }
}
