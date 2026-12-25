// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Speech.Synthesis;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The markdown stripper: formatting characters go, the content stays, so the voice reads words and never
/// "Raute" or "Stern".
/// </summary>
[TestFixture]
public class TtsTextSanitizerTests
{
    [Test]
    public void Headings_lose_the_hash_markers()
    {
        TtsTextSanitizer.Sanitize("### Die Ansicht Bestellungen\nText dazu.").ShouldBe("Die Ansicht Bestellungen\nText dazu.");
    }

    [Test]
    public void Bold_and_italic_keep_their_content()
    {
        TtsTextSanitizer.Sanitize("Die **versiegelte Bestellung** ist *unveränderlich*.").ShouldBe("Die versiegelte Bestellung ist unveränderlich.");
    }

    [Test]
    public void Inline_code_and_links_keep_their_labels()
    {
        TtsTextSanitizer.Sanitize("Der Button `Speichern` öffnet [die Planung](https://example.com/schedule).").ShouldBe("Der Button Speichern öffnet die Planung.");
    }

    [Test]
    public void List_bullets_and_quotes_lose_their_markers()
    {
        TtsTextSanitizer.Sanitize("- Erster Punkt\n- Zweiter Punkt\n> Hinweis").ShouldBe("Erster Punkt\nZweiter Punkt\nHinweis");
    }

    [Test]
    public void Code_fences_lose_the_fence_lines_but_keep_the_text()
    {
        var result = TtsTextSanitizer.Sanitize("Vorher\n```text\nInhalt\n```\nNachher");

        result.ShouldContain("Inhalt");
        result.ShouldNotContain("```");
    }

    [Test]
    public void Table_pipes_become_spaces_and_the_separator_row_goes()
    {
        var result = TtsTextSanitizer.Sanitize("| Spalte A | Spalte B |\n|---|---|\n| Wert 1 | Wert 2 |");

        result.ShouldNotContain("|");
        result.ShouldNotContain("---");
        result.ShouldContain("Spalte A");
        result.ShouldContain("Wert 2");
    }

    [Test]
    public void Images_keep_their_alt_text_and_rules_go()
    {
        TtsTextSanitizer.Sanitize("![Logo](https://example.com/a.png)\n---\n__stark__").ShouldBe("Logo\n\nstark");
    }

    [Test]
    public void Three_or_more_line_breaks_shrink_to_two()
    {
        TtsTextSanitizer.Sanitize("Eins.\n\n\n\nZwei.").ShouldBe("Eins.\n\nZwei.");
    }

    [Test]
    public void Plain_text_stays_untouched()
    {
        TtsTextSanitizer.Sanitize("Ganz normaler Satz ohne Formatierung.").ShouldBe("Ganz normaler Satz ohne Formatierung.");
    }

    [TestCase("Summe 5*3*2")]
    [TestCase("2*3*4")]
    [TestCase("5 * 3 * 2")]
    [TestCase("5 *3* 2")]
    [TestCase("2**3**4 und a**2+b**2")]
    [TestCase("Ordner **/bin/** leeren")]
    [TestCase("Dateien (*.txt,*.pdf)")]
    [TestCase("- 500 CHF")]
    [TestCase("* 500 CHF")]
    [TestCase("- CHF 500")]
    [TestCase("- Fr. 500")]
    [TestCase("- \u20AC 5")]
    [TestCase("+ 41 44 000 00 00")]
    [TestCase("> 100 CHF")]
    [TestCase("file[1](v2).txt")]
    [TestCase("list[0](5)")]
    [TestCase("[Vertrag](Ziff.3)")]
    [TestCase("[Vertrag](Abs.2/Ziff.3)")]
    [TestCase("[Vertrag](Seite:drei)")]
    [TestCase("[Vertrag](z.B.)")]
    [TestCase("[Vertrag](v2.0)")]
    [TestCase("[Vertrag](#3a)")]
    [TestCase("[Vertrag](sofort?)")]
    [TestCase("[80 CHF](/Std.)")]
    [TestCase("[80 CHF](/h)")]
    [TestCase("[Preis](/kg)")]
    [TestCase("[5 mg](/kg/d)")]
    [TestCase("5 mg/kg/d")]
    [TestCase("[80 CHF](/std/person)")]
    [TestCase("[Preis](/person/nacht)")]
    [TestCase("[5](/mg/kg/d)")]
    [TestCase("[Dosis](/kg/24h)")]
    [TestCase("[80 CHF](/nacht/2)")]
    [TestCase("[Dosis](/kg/24)")]
    [TestCase("[100 CHF](./.5%)")]
    [TestCase("[Lösung](?x=5)")]
    [TestCase("[Posten](#dringend)")]
    [TestCase("[Seite](/notes/0f8fad5b-d9cb-469f-a165-70867728950e)")]
    [TestCase("[Seite](/settings/general?tab=voice)")]
    [TestCase("[Seite](/bilder/plan.png)")]
    [TestCase("[Seite](../docs/page)")]
    [TestCase("[Seite](bericht.pdf)")]
    [TestCase("![Seite](bild.png)")]
    [TestCase("[Seite](/notes/123)")]
    [TestCase("[Seite](#kapitel)")]
    [TestCase("[Posten](#position-3)")]
    [TestCase("[Posten](#nr3)")]
    [TestCase("[Posten](#pos-3)")]
    [TestCase("[Planung](/settings/general)")]
    [TestCase("[Rot](#ff0000)")]
    [TestCase("[Büro](Tel:0440000000)")]
    [TestCase("[80](CHF/Stunde)")]
    [TestCase("Achtung![Vertrag](Ziff.3)")]
    [TestCase("- Raum 5")]
    [TestCase("- Beratung (3 Stunden)")]
    [TestCase("- US$ 500")]
    [TestCase("- ca. CHF 500")]
    [TestCase("- Skonto 20 CHF")]
    [TestCase("- Rabatt 5%")]
    [TestCase("- minus 500")]
    [TestCase("* * * * * /usr/local/bin/backup.sh")]
    [TestCase("*-2024*")]
    [TestCase("*rechnung*-2024.pdf")]
    [TestCase("*test*.{js,ts}")]
    [TestCase("x = (a+b) *c* d")]
    [TestCase("5 *x* 3")]
    [TestCase("2 **a** 3")]
    [TestCase("x **2** y")]
    [TestCase("a__b__c")]
    [TestCase("# 5 Schrauben")]
    [TestCase("3. drei\n7. sieben")]
    public void Characters_that_are_content_stay(string text)
    {
        TtsTextSanitizer.Sanitize(text).ShouldBe(text);
        new SpokenTextPreparer(new NoSpokenTextFilter()).Prepare(text, "de").ShouldBe(text);
    }

    [TestCase("**Konto:** 5", "Konto: 5")]
    [TestCase("**Konto** 5", "Konto 5")]
    [TestCase("***Beides***, (*neu*) und **500 CHF**.", "Beides, (neu) und 500 CHF.")]
    [TestCase("- **5** Franken", "- 5 Franken")]
    [TestCase("Kosten 5 *netto* 3", "Kosten 5 netto 3")]
    [TestCase("* **Anna** kommt", "Anna kommt")]
    [TestCase("Kosten **500** bis 600", "Kosten 500 bis 600")]
    [TestCase("*aa **bb** cc*", "aa bb cc")]
    [TestCase("**Netto**-Preis", "Netto-Preis")]
    [TestCase("Die 5 *besten* Lieferanten", "Die 5 besten Lieferanten")]
    public void Clear_markers_go(string text, string spoken)
    {
        TtsTextSanitizer.Sanitize(text).ShouldBe(spoken);
    }

    [TestCase("[Seite](https://example.com/a?b=1#c)")]
    [TestCase("[Seite](HTTP://EXAMPLE.COM)")]
    [TestCase("[Seite](mailto:info@example.com)")]
    [TestCase("[Seite](tel:0440000000)")]
    [TestCase("[Seite](www.example.com)")]
    [TestCase("![Seite](https://example.com/bild.png)")]
    public void A_clear_address_is_not_spoken(string text)
    {
        TtsTextSanitizer.Sanitize(text).ShouldBe("Seite");
    }

    [TestCase("[a](")]
    [TestCase("[a](x")]
    [TestCase("![a](https://x")]
    [TestCase("[a](x.png")]
    [TestCase("[")]
    public void Many_link_starts_take_no_long_time(string start)
    {
        var text = string.Concat(Enumerable.Repeat(start, 20000));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        TtsTextSanitizer.Sanitize(text).ShouldBe(text);

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [TestCase("```Preis 80 CHF\nText")]
    [TestCase("```80\nText")]
    public void Content_behind_the_marks_of_a_fence_stays(string text)
    {
        ContentOf(new SpokenTextPreparer(new NoSpokenTextFilter()).Prepare(text, "de") ?? string.Empty).ShouldBe(ContentOf(text));
    }

    [Test]
    public void Code_between_fences_on_one_line_stays()
    {
        new SpokenTextPreparer(new NoSpokenTextFilter()).Prepare("```Betrag 500 CHF```", "de").ShouldBe("Betrag 500 CHF");
    }

    [Test]
    public void Letters_digits_and_signs_stay_in_order_for_random_texts()
    {
        string[] pieces =
        [
            "*", "**", "***", "`5", "a`", "- ", "* ", "+ ", "-", "+", "1. ", "07) ", "# ", "## ", "> ", "[", "(", ")", "\\", "_", "__", "~",
            ":", ",", ".", "/", "\"", " ", " ", " ", "   ", "\n", "\n", "\n\n", "5", "12", "3.50", "CHF", "\u20AC", "$", "a", "Wort", "\u00E9", "\u00A0",
        ];
        var random = new Random(20261225);
        var preparer = new SpokenTextPreparer(new NoSpokenTextFilter());
        for (var count = 0; count < 20000; count++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 24)).Select(_ => pieces[random.Next(pieces.Length)]));

            ContentOf(preparer.Prepare(text, "de") ?? string.Empty).ShouldBe(ContentOf(text), text);
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Blank_text_comes_back_as_it_is(string text)
    {
        TtsTextSanitizer.Sanitize(text).ShouldBe(text);
    }

    private static string ContentOf(string text) =>
        string.Concat(Regex.Matches(Regex.Replace(text, @"[*`_#>\[\]]", string.Empty), @"[\p{L}\p{N}+]|-(?=[^\n]*[\p{N}\p{Sc}])"));
}
