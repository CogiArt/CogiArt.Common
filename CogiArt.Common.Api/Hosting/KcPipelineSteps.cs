// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Finds the places in the source of an app that can answer a request outside its routes, where no kind (<see cref="KcWriteKinds"/>)
/// applies: <c>Use</c>, <c>UseWhen</c>, <c>UseMiddleware</c>, <c>Run</c>, <c>Map</c> and <c>MapWhen</c>. For a guard test of the app,
/// which compares them with its own short list, so a new place is looked at. It reads text, so a call of the same name on something else
/// is listed as well; ready-made steps such as static files or status pages are not.
/// </summary>
public static partial class KcPipelineSteps
{
    private const string SourceFiles = "*.cs";
    private static readonly string[] BuildFolders = ["bin", "obj"];

    /// <param name="sourceFolder">The folder of the app's API project</param>
    /// <returns>One entry <c>folder/File.cs: Call</c> for each place, sorted; the same call twice in a file is there twice</returns>
    public static IReadOnlyList<string> In(string sourceFolder) =>
        Directory.EnumerateFiles(sourceFolder, SourceFiles, SearchOption.AllDirectories)
            .Select(file => (File: file, Name: Path.GetRelativePath(sourceFolder, file).Replace('\\', '/')))
            .Where(entry => !BuildFolders.Contains(entry.Name.Split('/')[0], StringComparer.OrdinalIgnoreCase))
            .SelectMany(entry => Step().Matches(File.ReadAllText(entry.File)).Select(match => $"{entry.Name}: {match.Groups[1].Value}"))
            .Order(StringComparer.Ordinal)
            .ToList();

    [GeneratedRegex(@"(?<!\bTask)(?<!\bnew \w+)\s*\.(UseMiddleware<[^()]+>(?=\s?\()|(?:UseMiddleware|UseWhen|MapWhen|Use|Run|Map)(?=\s?\((?!\))))", RegexOptions.CultureInvariant)]
    private static partial Regex Step();
}
