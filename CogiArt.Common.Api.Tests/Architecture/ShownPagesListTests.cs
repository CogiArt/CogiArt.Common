// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

[TestFixture]
public class ShownPagesListTests
{
    private const string UiList = "CogiArt.Common.Ui/src/core/shell/kc-shell-pages.constants.ts";

    [Test]
    public void The_server_names_exactly_the_pages_the_ui_list_holds()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), UiList));
        var table = source[source.IndexOf("export const KC_SHOWN_PAGES", StringComparison.Ordinal)..];

        var inUi = Regex.Matches(table, @"^  (?<role>listen|write|conduct|research): \{(?<pages>[^}]*)\}", RegexOptions.Multiline)
            .SelectMany(role => Regex.Matches(role.Groups["pages"].Value, @"'?(?<name>[a-z][a-z0-9-]*)'?:\s*'")
                .Select(page => new KcShownPage(role.Groups["role"].Value, page.Groups["name"].Value)))
            .ToList();

        inUi.ShouldNotBeEmpty();
        inUi.ShouldBe(KcShownPages.All, ignoreOrder: true);
    }
}
