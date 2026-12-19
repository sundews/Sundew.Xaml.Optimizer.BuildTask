// --------------------------------------------------------------------------------------------------------------------
// <copyright file="FileHelper.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Internal;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

internal static class FileHelper
{
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    public static async Task<string> ReadAllTextAsync(string filePath)
    {
        var stringBuilder = new StringBuilder();
        using var fileStream = File.OpenRead(filePath);
        using var streamReader = new StreamReader(fileStream);
        var line = await streamReader.ReadLineAsync();
        while (line != null)
        {
            stringBuilder.AppendLine(line);
            line = await streamReader.ReadLineAsync();
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// Writes the content as utf-8 without a byte order mark, unless the file already holds exactly that content.
    /// <para>
    /// The staged files become inputs of the markup compiler and, through NewCompiles and NewAdditionalFiles, of
    /// CoreCompile, which compare timestamps. Rewriting an unchanged file would make every build look like a change and
    /// rerun csc and everything after it, such as ILC. An unchanged file therefore keeps its timestamp.
    /// </para>
    /// </summary>
    /// <param name="filePath">The file path.</param>
    /// <param name="content">The content.</param>
    /// <returns>A task returning <c>true</c> if the file was written; otherwise <c>false</c>.</returns>
    public static Task<bool> WriteAllTextAsync(string filePath, string content)
    {
        return Task.FromResult(WriteAllBytesIfChanged(filePath, Utf8NoBom.GetBytes(content)));
    }

    /// <summary>
    /// Writes the bytes, unless the file already holds exactly these bytes, in which case it keeps its timestamp.
    /// </summary>
    /// <param name="filePath">The file path.</param>
    /// <param name="bytes">The bytes.</param>
    /// <returns><c>true</c> if the file was written; otherwise <c>false</c>.</returns>
    public static bool WriteAllBytesIfChanged(string filePath, byte[] bytes)
    {
        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Exists && fileInfo.Length == bytes.Length && File.ReadAllBytes(filePath).AsSpan().SequenceEqual(bytes))
        {
            return false;
        }

        // FileMode.Create truncates, whereas File.OpenWrite would leave the tail of a longer previous content in place.
        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        fileStream.Write(bytes, 0, bytes.Length);
        return true;
    }

    /// <summary>
    /// Writes the lines, each followed by a line feed, unless the file already holds exactly that content.
    /// </summary>
    /// <param name="filePath">The file path.</param>
    /// <param name="lines">The lines.</param>
    /// <returns><c>true</c> if the file was written; otherwise <c>false</c>.</returns>
    public static bool WriteAllLinesIfChanged(string filePath, IEnumerable<string> lines)
    {
        var stringBuilder = new StringBuilder();
        foreach (var line in lines)
        {
            stringBuilder.Append(line).Append('\n');
        }

        return WriteAllBytesIfChanged(filePath, Utf8NoBom.GetBytes(stringBuilder.ToString()));
    }
}