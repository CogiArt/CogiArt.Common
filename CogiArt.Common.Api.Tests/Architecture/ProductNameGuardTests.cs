// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

[TestFixture]
public class ProductNameGuardTests
{
    private static readonly string[] ProductNames = ["Auditus", "Dictor", "Dodi", "Klacksy"];

    [Test]
    public void Library_never_names_an_including_app()
    {
        var offenders = RepositoryPaths.LibrarySourceFiles()
            .Where(path => ProductNames.Any(name => File.ReadAllText(path).Contains(name, StringComparison.OrdinalIgnoreCase)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
