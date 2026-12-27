// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// The owner's details are written through their own routes only and read through the store or a link: no tool, no link route and
/// no access rule of the library reaches them.
/// </summary>
[TestFixture]
public class AboutMeReadOnlyGuardTests
{
    [TestCase("IOwnerAboutMeStore", "AboutMe/", "Core/")]
    [TestCase("AboutMeRoutes", "AboutMe/")]
    [TestCase("IOwnerAboutMeReader", "AboutMe/", "Core/", "AppLink/Source/")]
    [TestCase("IAboutMeReader", "AboutMe/")]
    public void Only_the_expected_folders_use(string type, params string[] folders)
    {
        var root = SourceFolder();
        var users = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(path => !path.StartsWith("bin/", StringComparison.Ordinal) && !path.StartsWith("obj/", StringComparison.Ordinal))
            .Where(path => File.ReadAllText(Path.Combine(root, path)).Contains(type, StringComparison.Ordinal))
            .ToList();

        users.ShouldNotBeEmpty();
        users.Where(path => !folders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal))).ShouldBeEmpty();
    }

    private static string SourceFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "CogiArt.Common.Api", "AboutMe")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "CogiArt.Common.Api");
    }
}
