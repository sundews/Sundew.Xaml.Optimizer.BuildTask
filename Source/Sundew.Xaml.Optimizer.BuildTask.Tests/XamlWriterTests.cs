// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlWriterTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using System.IO;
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
    public void LineEnding_ThenItIsALineFeed()
    {
        XamlWriter.LineEnding.Should().Be("\n");
    }

    [Test]
    [Arguments(AlignedView)]
    [Arguments(TabbedView)]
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
    /// An attribute added by an optimizer has no formatting of its own, so it follows the formatting of the element it
    /// is added to rather than extending the last line of a multi line start tag.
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
            .Replace(
                "x:Class=\"Test.View\">",
                "x:Class=\"Test.View\"" + XamlWriter.LineEnding + "             xmlns:sx=\"http://sundew.dev/xaml\">")
            .Replace("<Grid Margin=\"8\">", "<sx:Grid Margin=\"8\">")
            .Replace("</Grid>", "</sx:Grid>");
        File.ReadAllText(stagedPath).Should().Be(expected);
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

    private static XDocument Parse(string text)
    {
        var xDocument = XDocument.Parse(
            text,
            LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo | LoadOptions.SetBaseUri);
        XamlWriter.PreserveFormatting(xDocument, text);
        return xDocument;
    }
}
