// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// Finds the repository root above the test directory and lists the C# sources the guards scan: the library, the tests, the tools and
/// the demo host, without build output and generated migrations.
/// </summary>
internal static class RepositoryPaths
{
    private const string ApiProjectFolder = "CogiArt.Common.Api";
    private const string TestProjectFolder = "CogiArt.Common.Api.Tests";
    private const string DemoFolder = "demo";
    private const string ToolsFolder = "tools";
    private static readonly string[] ExcludedSegments = ["bin", "obj", "Migrations", "node_modules"];

    internal static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, ApiProjectFolder)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found above the test directory.");
    }

    internal static string ApiRoot() => Path.Combine(RepositoryRoot(), ApiProjectFolder);

    internal static IEnumerable<string> LibrarySourceFiles() => SourceFiles(ApiRoot());

    internal static IEnumerable<string> AllSourceFiles() =>
        new[] { ApiProjectFolder, TestProjectFolder, DemoFolder, ToolsFolder }
            .Select(folder => Path.Combine(RepositoryRoot(), folder))
            .Where(Directory.Exists)
            .SelectMany(SourceFiles);

    internal static string Relative(string path) => Path.GetRelativePath(RepositoryRoot(), path);

    private static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => ExcludedSegments.Contains(segment)));
}
