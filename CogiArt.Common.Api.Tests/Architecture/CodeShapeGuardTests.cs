// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

[TestFixture]
public class CodeShapeGuardTests
{
    [Test]
    public void Every_source_file_declares_one_top_level_type_named_like_the_file()
    {
        var offenders = RepositoryPaths.AllSourceFiles()
            .Where(path =>
            {
                var names = CodeShapeRules.TopLevelTypeNames(File.ReadAllText(path));
                return names.Count > 1 || (names.Count == 1 && names[0] != Path.GetFileNameWithoutExtension(path));
            })
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Library_has_no_magic_numbers()
    {
        var offenders = RepositoryPaths.LibrarySourceFiles()
            .SelectMany(path => CodeShapeRules.MagicNumberLines(File.ReadAllText(path))
                .Select(line => $"{RepositoryPaths.Relative(path)}:{line}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
