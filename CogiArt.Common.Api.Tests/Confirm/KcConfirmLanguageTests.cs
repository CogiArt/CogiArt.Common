// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Confirm;

/// <summary>
/// Only a language the app supports is taken from the page.
/// </summary>
[TestFixture]
public class KcConfirmLanguageTests
{
    [TestCase("de", "de")]
    [TestCase("DE", null)]
    [TestCase("xx", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Only_a_supported_language_is_taken(string? named, string? expected)
    {
        var language = new KcConfirmLanguage(Options.Create(new CogiArtCommonOptions { SupportedUiLanguages = ["de", "en"] }));

        language.Take(named);

        language.Value.ShouldBe(expected);
    }
}
