// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The fixed OutcomeUnknown notice: one sentence per language (en, de, fr, it) that names the connection twice, a culture name picks its
/// language, any other language or none gives English, and the outcome's English text is that English notice.
/// </summary>
[TestFixture]
public class McpClientOutcomeUnknownTextsTests
{
    private const string Name = "Dictor";
    private const int TimesNamed = 2;
    private const int Languages = 4;

    [TestCase(null, McpClientOutcomeUnknownTexts.English)]
    [TestCase("en", McpClientOutcomeUnknownTexts.English)]
    [TestCase("de", McpClientOutcomeUnknownTexts.German)]
    [TestCase("de-CH", McpClientOutcomeUnknownTexts.German)]
    [TestCase("fr_CH", McpClientOutcomeUnknownTexts.French)]
    [TestCase("IT", McpClientOutcomeUnknownTexts.Italian)]
    [TestCase("es", McpClientOutcomeUnknownTexts.English)]
    public void The_notice_is_in_the_language_and_names_the_connection(string? language, string template)
    {
        var text = McpClientOutcomeUnknownTexts.For(Name, language);

        text.ShouldBe(string.Format(System.Globalization.CultureInfo.InvariantCulture, template, Name));
        (text.Length - text.Replace(Name, string.Empty, StringComparison.Ordinal).Length).ShouldBe(Name.Length * TimesNamed);
    }

    [Test]
    public void The_four_languages_differ() =>
        new[] { McpClientOutcomeUnknownTexts.English, McpClientOutcomeUnknownTexts.German, McpClientOutcomeUnknownTexts.French, McpClientOutcomeUnknownTexts.Italian }
            .Distinct().Count().ShouldBe(Languages);

    [Test]
    public void The_outcome_has_its_own_english_text() =>
        McpClientCallTexts.Of(McpClientCallOutcome.OutcomeUnknown).ShouldBe(McpClientCallTexts.OutcomeUnknown);
}
