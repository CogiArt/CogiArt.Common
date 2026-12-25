// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// What the voice gets for one sentence: markdown stripped, the app's spoken-text filter applied (here a fake that replaces one
/// token), format characters removed, trimmed, and the filter once more as the very last step; null when nothing speakable is left.
/// The length is not checked here (the route checks the input). How an app finds its tokens is its own filter's matter and tested
/// there.
/// </summary>
[TestFixture]
public class SpokenTextPreparerTests
{
    private const int MaxChars = SpeechSynthesisRules.MaxTextChars;

    [Test]
    public void Markdown_and_tokens_are_removed()
    {
        Preparer().Prepare("**Wichtig:** NAME-0001 meldet sich [hier](https://example.com/x).", "de").ShouldBe("Wichtig: unknown meldet sich hier.");
    }

    [Test]
    public void The_filter_gets_the_language_of_the_voice()
    {
        var filter = new FakeSpokenTextFilter();

        new SpokenTextPreparer(filter).Prepare("NAME-0001 a ecrit.", "fr").ShouldBe("unknown a ecrit.");

        filter.Inputs.Select(input => input.Language).ShouldAllBe(language => language == "fr");
    }

    [Test]
    public void Bidi_and_zero_width_characters_are_removed()
    {
        Preparer().Prepare("Hal\u200Blo \u202EWelt\u202C.", "de").ShouldBe("Hallo Welt.");
    }

    [Test]
    public void A_token_that_grows_when_replaced_is_still_spoken()
    {
        var text = string.Concat(Enumerable.Repeat("NAME-0001 ", MaxChars / "NAME-0001 ".Length));

        var prepared = new SpokenTextPreparer(new FakeSpokenTextFilter("sconosciuto")).Prepare(text, "it");

        prepared.ShouldNotBeNull();
        prepared.ShouldNotContain("NAME-0001");
        prepared.Length.ShouldBeGreaterThan(text.Trim().Length);
    }

    [TestCase("---")]
    [TestCase("```")]
    [TestCase("```csharp")]
    [TestCase("|---|---|")]
    [TestCase("   ")]
    [TestCase("\u200B\u200B")]
    public void Only_markup_gives_nothing(string text)
    {
        Preparer().Prepare(text, "de").ShouldBeNull();
    }

    [Test]
    public void Unpaired_emphasis_markers_from_a_sentence_cut_are_removed()
    {
        Preparer().Prepare("**Wichtig: die Frist", "de").ShouldBe("Wichtig: die Frist");
        Preparer().Prepare("l\u00E4uft heute ab.**", "de").ShouldBe("l\u00E4uft heute ab.");
        Preparer().Prepare("`halber Code", "de").ShouldBe("halber Code");
        Preparer().Prepare("## Titel ohne Ende", "de").ShouldBe("Titel ohne Ende");
    }

    [Test]
    public void A_token_hidden_by_a_format_character_is_caught_by_the_last_filter_pass()
    {
        Preparer().Prepare("Frau NAME\u200B-0001 kommt.", "de").ShouldBe("Frau unknown kommt.");
    }

    [Test]
    public void Words_and_numbers_the_filter_leaves_alone_are_spoken()
    {
        Preparer().Prepare("Das ist meine IBAN.", "de").ShouldBe("Das ist meine IBAN.");
        Preparer().Prepare("Bitte schreibe heute an NAME. ", "de").ShouldBe("Bitte schreibe heute an NAME.");
        Preparer().Prepare("2026 beginnt gut", "de").ShouldBe("2026 beginnt gut");
        Preparer().Prepare("Ruf 0800 an", "de").ShouldBe("Ruf 0800 an");
    }

    [Test]
    public void Accents_stay_in_the_spoken_text()
    {
        Preparer().Prepare("Z\u00FCrich, caf\u00E9 und NAME-0001.", "fr").ShouldBe("Z\u00FCrich, caf\u00E9 und unknown.");
    }

    [Test]
    public void Without_an_app_filter_the_preparer_keeps_a_token_like_word()
    {
        new SpokenTextPreparer(new NoSpokenTextFilter()).Prepare("NAME-0001 kommt.", "de").ShouldBe("NAME-0001 kommt.");
    }

    [Test]
    public void The_filter_runs_after_the_format_characters_are_removed()
    {
        var filter = new FakeSpokenTextFilter();

        new SpokenTextPreparer(filter).Prepare("**Hal\u200Blo** NAME-0001.", "de").ShouldBe("Hallo unknown.");

        filter.Inputs.Count.ShouldBe(2);
        filter.Inputs[0].Text.ShouldContain("\u200B");
        filter.Inputs[1].Text.ShouldNotContain("\u200B");
        filter.Inputs[1].Text.ShouldBe("Hallo unknown.");
    }

    private static SpokenTextPreparer Preparer() => new(new FakeSpokenTextFilter());
}
