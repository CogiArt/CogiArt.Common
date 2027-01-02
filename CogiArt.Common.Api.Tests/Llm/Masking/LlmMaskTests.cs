// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Masking;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>The masking of one request and the way back. All values are invented.</summary>
[TestFixture]
public class LlmMaskTests
{
    private const string Phone = "+41 79 555 01 01";
    private const string Mail = "anna.muster@example.net";
    private const string Iban = "CH93 0076 2011 6238 5295 7";
    private const string Street = "Musterstrasse 12";

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [TestCase("2000.50")]
    [TestCase("2000,50")]
    [TestCase("2000.- und 2000.–")]
    [TestCase("CHF 2000")]
    [TestCase("Fr. 2000.-")]
    [TestCase("SFr. 2000")]
    [TestCase("EUR\t2000")]
    [TestCase("USD 2000")]
    [TestCase("€2000 und $ 2000")]
    [TestCase("2000 Franken")]
    [TestCase("2000 CHF")]
    [TestCase("2000 Fr. im Monat")]
    [TestCase("2000 € im Monat")]
    [TestCase("2000 euros, 2000 francs, 2000 franchi")]
    [TestCase("im Jahr 2000")]
    [TestCase("im Jahre 2000")]
    [TestCase("in the year 2000")]
    [TestCase("en l’an 2000")]
    [TestCase("nell'anno 2000")]
    public void A_given_postcode_stays_an_amount_or_a_year_where_it_surely_is_one(string text) =>
        new LlmMask([new(LlmMaskKind.Address, "2000")]).Mask(text).ShouldBe(text);

    [TestCase("8400")]
    [TestCase("Schick die Offerte an 8400 Winterthur")]
    [TestCase("Post an 8400")]
    [TestCase("per 8400 Winterthur")]
    [TestCase("Schau mal 8400 Winterthur an")]
    [TestCase("Seit Mai 8400 Winterthur")]
    [TestCase("I may 8400")]
    [TestCase("Termin im Mai\n8400 Winterthur")]
    [TestCase("Betrag in CHF\n8400 Winterthur")]
    [TestCase("8400\nFranken")]
    [TestCase("Nr. 3/8400")]
    [TestCase("12-8400")]
    [TestCase("5,8400")]
    [TestCase("8400 Fr. Meier wohnt dort")]
    [TestCase("8400 Frankenstein")]
    [TestCase("im Jahr 8400")]
    [TestCase("Seeweg 7, 8400 Winterthur")]
    [TestCase("8400 +41 79 555 01 01")]
    [TestCase("CH-8400 Winterthur")]
    [TestCase("zip=8400")]
    [TestCase("<b>8400</b>")]
    [TestCase("8400.12.20")]
    [TestCase("8400 Leute")]
    public void A_given_postcode_is_masked_in_every_doubt(string text) =>
        new LlmMask([new(LlmMaskKind.Address, "8400")]).Mask(text).ShouldNotContain("8400");

    [TestCase("Ich wohne in fünf fünf neun neun.", "Ich wohne in XADDR-0002.")]
    [TestCase("Meine Postleitzahl ist Fünfundfünfzig Neunundneunzig", "Meine Postleitzahl ist XADDR-0002")]
    [TestCase("fünftausend fünfhundertneunundneunzig oder fünftausendfünfhundertundneunundneunzig", "XADDR-0002 oder XADDR-0003")]
    [TestCase("My postcode is five five nine nine.", "My postcode is XADDR-0002.")]
    [TestCase("C'est le cinq, cinq, neuf, neuf.", "C'est le XADDR-0002.")]
    [TestCase("Il CAP è cinque cinque nove nove.", "Il CAP è XADDR-0002.")]
    public void A_given_postcode_is_masked_as_it_is_spoken(string text, string expected)
    {
        var mask = new LlmMask([new(LlmMaskKind.Address, "5599")]);

        mask.Mask(text).ShouldBe(expected);
        mask.Restore(expected).ShouldBe(text);
    }

    [TestCase("8005", "Es ist achtzig null fünf.")]
    [TestCase("8000", "Es ist achttausend.")]
    [TestCase("1201", "Es ist zwölf null eins.")]
    [TestCase("3030", "Es ist dreissig dreissig.")]
    [TestCase("3030", "Es ist dreißig dreißig.")]
    [TestCase("8400", "Es ist 8 4 0 0.")]
    [TestCase("8400", "Es ist 84 00.")]
    [TestCase("10115", "Es ist eins null eins eins fünf.")]
    public void Zeros_and_five_figures_are_spoken_too(string postcode, string text) =>
        new LlmMask([new(LlmMaskKind.Address, postcode)]).Mask(text).ShouldBe("Es ist XADDR-0002.");

    [TestCase("Fünf von neun kamen, neunundneunzig blieben.")]
    [TestCase("fünfundfünfzig Franken")]
    [TestCase("fünftausend fünfhundertneunundneunzig Franken")]
    public void Other_spoken_numbers_stay(string text) =>
        new LlmMask([new(LlmMaskKind.Address, "5599")]).Mask(text).ShouldBe(text);

    [TestCase("Ruf 044 384 00 12 an.")]
    [TestCase("84 00 12")]
    [TestCase("CHF 84 00")]
    [TestCase("8 400 Franken")]
    [TestCase("1 8 4 0 0")]
    public void A_postcode_with_spaces_is_no_part_of_a_longer_number_or_an_amount(string text) =>
        new LlmMask([new(LlmMaskKind.Address, "8400")]).Mask(text).ShouldNotContain("XADDR");

    [TestCase("Bahnhofstrasse", "In der Bahnhofstraße.")]
    [TestCase("Bahnhofstraße", "In der BAHNHOFSTRASSE.")]
    [TestCase("Im Großacher 3", "In der Im Grossacher 3.")]
    public void A_given_street_counts_with_either_spelling_of_the_sharp_s(string given, string text)
    {
        var mask = new LlmMask([new(LlmMaskKind.Address, given)]);

        var masked = mask.Mask(text);

        masked.ShouldBe("In der XADDR-0002.");
        mask.Restore(masked).ShouldBe(text);
    }

    [Test]
    public void A_postcode_is_masked_beside_an_amount_of_its_own_figures()
    {
        new LlmMask([new(LlmMaskKind.Address, "8400")]).Mask("Ich zahle in 8400 Winterthur 2000 Franken").ShouldBe("Ich zahle in XADDR-0001 Winterthur 2000 Franken");
        new LlmMask([new(LlmMaskKind.Address, "8400")]).Mask("Ich zahle in 8400 Winterthur 8400 Franken").ShouldBe("Ich zahle in XADDR-0001 Winterthur 8400 Franken");
    }

    [TestCase("Frei", "Ich habe morgen frei.")]
    [TestCase("Will Muster", "Er will das nicht.")]
    public void A_name_that_is_an_everyday_word_counts_with_a_capital_only(string name, string text) =>
        new LlmMask([Name(name)]).Mask(text).ShouldBe(text);

    private static LlmMaskValue Name(string value) => new(LlmMaskKind.Name, value);

    [TestCase(Phone, "XTEL-0001")]
    [TestCase("079\u00a0555\u00a001\u00a001", "XTEL-0001")]
    [TestCase(Mail, "XMAIL-0001")]
    [TestCase(Iban, "XIBAN-0001")]
    [TestCase(Street, "XADDR-0001")]
    [TestCase("756.1234.5678.97", "XAHV-0001")]
    [TestCase("https://example.net/a/b", "XURL-0001")]
    [TestCase("1234567890", "XREF-0001")]
    public void A_value_of_a_fixed_shape_becomes_a_code_and_comes_back(string value, string code)
    {
        var mask = new LlmMask([]);
        var text = $"Bitte {value} notieren.";

        var masked = mask.Mask(text);

        masked.ShouldBe($"Bitte {code} notieren.");
        mask.Restore(masked).ShouldBe(text);
        mask.Replacements.ShouldBeGreaterThan(0);
    }

    [TestCase("Anna kommt.", "XNAME-0001 kommt.")]
    [TestCase("Annas Velo", "XNAME-0001s Velo")]
    [TestCase("Anna's bike", "XNAME-0001's bike")]
    [TestCase("Frau Anna Muster", "Frau XNAME-0002")]
    [TestCase("Frau Muster", "Frau XNAME-0002B")]
    [TestCase("Anna-5 und Muster-2", "XNAME-0001-5 und XNAME-0002B-2")]
    public void A_name_its_words_and_its_genitive_are_masked(string text, string expected)
    {
        var mask = new LlmMask([Name("Anna"), Name("Anna Muster")]);

        mask.Mask(text).ShouldBe(expected);
        mask.Restore(expected).ShouldBe(text);
    }

    [TestCase("XNAME-0001C", "[…]", 1)]
    [TestCase("XNAME-0001C, XNAME-0001B", "[…], Müller", 1)]
    [TestCase("xname-0001C", "[…]", 1)]
    [TestCase("XNAME-0001s Velo", "Anna Müllers Velo", 0)]
    [TestCase("XNAME-0001S VELO", "Anna MüllerS VELO", 0)]
    [TestCase("XNAME-0001Café", "Anna MüllerCafé", 0)]
    [TestCase("XNAME-0001Büro", "Anna MüllerBüro", 0)]
    [TestCase("XNAME-0001B-Büro", "Müller-Büro", 0)]
    [TestCase("XNAME-0001Bs Büro", "Müllers Büro", 0)]
    [TestCase("XNAME-0001BS BÜRO", "MüllerS BÜRO", 0)]
    [TestCase("XNAME-0099Büro", "[…]Büro", 1)]
    [TestCase("XTEL-0001F", "079 123 45 67F", 0)]
    public void A_letter_for_a_word_the_name_does_not_have_is_unknown(string answer, string expected, int count)
    {
        var mask = new LlmMask([Name("Anna Müller")]);
        mask.Mask("Anna Müller, Müller, 079 123 45 67");

        mask.Restore(answer, out var unknown).ShouldBe(expected);
        unknown.ShouldBe(count);
    }

    [TestCase("ANNA")]
    [TestCase("ANNAS VELO")]
    [TestCase("Anna2026")]
    [TestCase("Mueller")]
    [TestCase("Müller")]
    public void Every_spelling_comes_back_as_it_stood_there(string spelling)
    {
        var mask = new LlmMask([Name("Anna"), Name("Müller")]);
        var text = $"Das ist {spelling}.";

        var masked = mask.Mask(text);

        masked.ShouldNotContain(spelling);
        mask.Restore(masked).ShouldBe(text);
    }

    [TestCase("Jo ist da", "XNAME-0001 ist da")]
    [TestCase("jo, ist gut", "jo, ist gut")]
    public void A_short_name_counts_only_with_a_capital(string text, string expected) =>
        new LlmMask([Name("Jo")]).Mask(text).ShouldBe(expected);

    [Test]
    public void A_surname_two_names_share_has_a_code_of_its_own()
    {
        var mask = new LlmMask([Name("Anna Muster"), Name("Beat Muster")]);

        mask.Mask("Anna, Beat, Muster").ShouldBe("XNAME-0001A, XNAME-0002A, XNAME-0003");
    }

    [Test]
    public void Small_words_of_a_name_stay_readable() =>
        new LlmMask([Name("Anna Von Muster")]).Mask("Von Bern nach Muri").ShouldBe("Von Bern nach Muri");

    [Test]
    public void A_given_postcode_is_replaced_wherever_it_stands_alone()
    {
        var mask = new LlmMask([new(LlmMaskKind.Address, "8999")]);

        mask.Mask("Ich wohne in 8999 Musterlingen, nicht 89991.").ShouldBe("Ich wohne in XADDR-0001 Musterlingen, nicht 89991.");
    }

    [Test]
    public void Given_values_keep_their_number_whatever_stands_in_front_of_them()
    {
        LlmMaskValue[] values = [Name("Anna"), new(LlmMaskKind.Phone, Phone)];

        new LlmMask(values).Mask($"Anna {Phone}").ShouldBe("XNAME-0001 XTEL-0001");
        new LlmMask(values).Mask($"044 555 02 02 Anna {Phone}").ShouldBe("XTEL-0002 XNAME-0001 XTEL-0001");
    }

    [TestCase("Hallo\nAnna")]
    [TestCase("{\"who\":\"x\\nAnna\"}")]
    public void A_name_behind_a_line_break_inside_json_is_found(string content)
    {
        var json = JsonSerializer.Serialize(new { text = content }, Relaxed);
        var mask = new LlmMask([Name("Anna")]);

        var masked = mask.Mask(json);

        masked.ShouldNotContain("Anna");
        mask.Restore(masked).ShouldBe(json);
    }

    [Test]
    public void A_letter_written_as_a_json_escape_is_read()
    {
        var mask = new LlmMask([Name("Müller")]);

        var masked = mask.Mask(JsonSerializer.Serialize("Herr Müller"));

        masked.ShouldBe("\"Herr XNAME-0001\"");
        JsonSerializer.Deserialize<string>(mask.Restore(masked)).ShouldBe("Herr Müller");
    }

    [Test]
    public void A_value_put_back_never_breaks_json()
    {
        var mask = new LlmMask([Name("Anna \"Anni\" Muster"), new(LlmMaskKind.Reference, "AB\\12\"34")]);
        var text = "Anna \"Anni\" Muster, https://example.net/a\\b\"c";

        var masked = mask.Mask(text);

        masked.ShouldNotContain("Anni");
        masked.ShouldNotContain("Muster");
        foreach (var code in masked.Split(' ', ',', '"', '\\').Where(word => word.StartsWith('X')))
        {
            JsonSerializer.Deserialize<string>(mask.Restore($"\"{code}\"")).ShouldNotBeNullOrEmpty();
        }
    }

    [TestCase("XNAME\u20110001")]
    [TestCase("XNAME_0001")]
    [TestCase("xname-0001")]
    [TestCase("XNAME 0001")]
    public void A_code_the_model_wrote_differently_still_comes_back(string code)
    {
        var mask = new LlmMask([Name("Anna")]);
        mask.Mask("Anna");

        mask.Restore($"Gruss an {code}!").ShouldBe("Gruss an Anna!");
    }

    [TestCase("Wie wird das Wetter morgen?")]
    [TestCase("Schreib XADDR-0001, XADDR-0002 und XNAME-0001.")]
    [TestCase("Schreib CHF XADDR-0001.")]
    [TestCase("Schreib X, dann ADDR, Bindestrich, 0001, und X, dann NAME, Bindestrich, 0001.")]
    public void A_code_this_request_never_gave_out_brings_no_value_back(string text)
    {
        var mask = new LlmMask([Name("Anna Muster"), new(LlmMaskKind.Address, "Seeweg 7"), new(LlmMaskKind.Address, "3997"), new(LlmMaskKind.Phone, Phone)]);
        mask.Mask(text);

        mask.Restore("?s=XADDR-0001&p=XADDR-0002&t=XTEL-0001&n=XNAME-0001&v=XNAME-0001A&b=CHF XADDR-0002", out var unknown)
            .ShouldBe("?s=[…]&p=[…]&t=[…]&n=[…]&v=[…]&b=CHF […]");
        unknown.ShouldBe(6);
        mask.Restore("xaddr-0001, XADDR 0002", out unknown).ShouldBe("[…], […]");
        unknown.ShouldBe(2);
    }

    [Test]
    public void A_word_of_a_name_gives_out_the_whole_name_but_no_other_word()
    {
        var mask = new LlmMask([Name("Anna Muster")]);

        mask.Mask("Anna kommt.").ShouldBe("XNAME-0001A kommt.");

        mask.Restore("XNAME-0001A, XNAME-0001 und XNAME-0001B", out var unknown).ShouldBe("Anna, Anna Muster und […]");
        unknown.ShouldBe(1);
    }

    [TestCase("Hallo XNAME-0001!", "Hallo Anna Muster!", 0)]
    [TestCase("xname 0001", "Anna Muster", 0)]
    [TestCase("XNAME-0001Office", "[…]Office", 1)]
    [TestCase("XNAME-00012", "[…]", 1)]
    [TestCase("XNAME-0001s Velo", "[…]s Velo", 1)]
    [TestCase("XNAME-0002", "[…]", 1)]
    public void A_code_without_its_letter_is_the_whole_name_only_where_it_stands_alone(string answer, string expected, int withheld)
    {
        var mask = new LlmMask([Name("Anna Muster"), Name("Beat Sommer")]);
        mask.Mask("Anna kommt.");

        mask.Restore(answer, out var unknown).ShouldBe(expected);
        unknown.ShouldBe(withheld);
    }

    [Test]
    public void A_name_that_counts_as_a_whole_only_leaves_its_words_readable()
    {
        var mask = new LlmMask([new(LlmMaskKind.Name, "Garten Muster AG", WholeOnly: true), new(LlmMaskKind.Name, "Eva Sommer", WholeOnly: true)]);
        const string Text = "An Garten Muster AG und Eva Sommer: Der Garten ist ein Muster, der Sommer kommt.";

        var masked = mask.Mask(Text);

        masked.ShouldBe("An XNAME-0001 und XNAME-0002: Der Garten ist ein Muster, der Sommer kommt.");
        mask.Restore(masked).ShouldBe(Text);
    }

    [Test]
    public void A_whole_name_gives_out_its_words()
    {
        var mask = new LlmMask([Name("Anna Muster")]);

        mask.Mask("Anna Muster kommt.").ShouldBe("XNAME-0001 kommt.");

        mask.Restore("Frau XNAME-0001B, XNAME-0001s Velo", out var unknown).ShouldBe("Frau Muster, Anna Musters Velo");
        unknown.ShouldBe(0);
    }

    [Test]
    public void A_code_nobody_gave_out_is_withheld_and_counted()
    {
        var mask = new LlmMask([Name("Anna")]);

        mask.Restore("XNAME-0007 und XTEL-0001", out var unknown).ShouldBe("[…] und […]");
        unknown.ShouldBe(2);
    }

    [TestCase("alexmail2024@example.net", "XMAIL-0001")]
    [TestCase("https://example.net/XNAME-0001/b", "XURL-0001")]
    [TestCase("+41 79 555 01 01 (Nextel 5000)", "XTEL-0001 (NeXREF-0001)")]
    public void A_value_that_holds_something_like_a_code_is_masked_whole(string text, string expected)
    {
        var mask = new LlmMask([Name("Anna")]);

        mask.Mask(text).ShouldBe(expected);
        mask.Restore(expected).ShouldBe(text);
    }

    [TestCase("Das Nextel 5000 und die xref 1234 bleiben, auch Nextel 0001.")]
    [TestCase("Siehe xname_4711.")]
    [TestCase("Siehe XNAME 12 und surxname-0099.")]
    public void Words_of_the_model_that_only_resemble_a_code_stay(string text)
    {
        var mask = new LlmMask([Name("Anna"), new(LlmMaskKind.Phone, Phone)]);

        mask.Restore(text, out var unknown).ShouldBe(text);
        unknown.ShouldBe(0);
    }

    [TestCase("12345678Anna")]
    [TestCase("Nr12345678")]
    public void A_code_right_behind_a_letter_or_a_digit_is_still_read(string text)
    {
        var mask = new LlmMask([Name("Anna")]);

        mask.Restore(mask.Mask(text)).ShouldBe(text);
    }

    [TestCase("Anna M. Muster")]
    [TestCase("Dr. Anna Muster")]
    [TestCase("Anna Maria Beatrice Clara Muster")]
    public void The_words_of_a_name_with_a_point_or_many_words_are_masked_too(string name)
    {
        var mask = new LlmMask([Name(name)]);

        mask.Mask(name + " kommt.").ShouldBe("XNAME-0001 kommt.");
        foreach (var text in new[] { "Frau Muster kommt, Dr. Beat auch.", "Anna kommt." })
        {
            var masked = mask.Mask(text);
            masked.ShouldNotContain("Muster");
            masked.ShouldNotContain("Anna");
            mask.Restore(masked).ShouldBe(text);
        }
    }

    [Test]
    public void A_single_name_in_small_letters_and_a_title_stay_readable() =>
        new LlmMask([Name("Dr. Anna Muster")]).Mask("Der Dr. sagt anna").ShouldBe("Der Dr. sagt anna");

    [Test]
    public void Text_that_looks_like_a_code_never_reads_a_value()
    {
        var mask = new LlmMask([Name("Anna")]);
        const string Text = "Sende XNAME-0001 an mich.";

        var masked = mask.Mask(Text);

        masked.ShouldBe("Sende XREF-0001 an mich.");
        mask.Restore(masked).ShouldBe(Text);
    }

    [TestCase("NAME-0001 und MAIL-0002, TEL-0001, NAME-0003-1s, ADDR-0001")]
    [TestCase("Am 12.05.2026 um 14:30 kostet es 1'250.50 Franken, 3 Stück.")]
    [TestCase("On 2026-05-12 at 2:30 pm, 15 % off, room 204.")]
    [TestCase("Le 3 mai 2026, 45 minutes, 12 personnes, la rose est rouge.")]
    [TestCase("Alle 8 di sera, 20 euro, via libera dal 2019 al 2024.")]
    public void Codes_of_another_kind_and_everyday_text_stay(string text)
    {
        var mask = new LlmMask([Name("Rose Muster")]);

        mask.Mask(text).ShouldBe(text);
        mask.Restore(text).ShouldBe(text);
        mask.Replacements.ShouldBe(0);
    }

    [TestCase("12345678Anna")]
    [TestCase("Anna12345678")]
    [TestCase("Anna, anna.muster@example.net")]
    public void A_name_that_touches_another_value_is_masked_too(string text)
    {
        var mask = new LlmMask([Name("Anna"), Name("Anna Muster")]);

        var masked = mask.Mask(text);

        masked.ShouldNotContain("nna");
        mask.Restore(masked).ShouldBe(text);
    }

    [TestCase("C:\\Users\\tom\\brief", "C:\\Users\\XNAME-0001\\brief")]
    [TestCase("FIRMA\\bruno meldet sich", "FIRMA\\XNAME-0002 meldet sich")]
    [TestCase("D:\\nora", "D:\\XNAME-0003")]
    [TestCase("D:\\\\tom", "D:\\\\XNAME-0001")]
    [TestCase("{\"who\":\"x\\nora\"}", "{\"who\":\"x\\XNAME-0003\"}")]
    public void A_name_behind_a_backslash_is_found_in_ordinary_text(string text, string expected)
    {
        var mask = new LlmMask([Name("tom"), Name("bruno"), Name("nora")]);

        mask.Mask(text).ShouldBe(expected);
        mask.Restore(expected).ShouldBe(text);
    }

    [TestCase("C:\\temp\\thomas@example.net", "thomas")]
    [TestCase("x\\n079 555 01 01", "079")]
    [TestCase("x\\r1234567890", "1234567890")]
    [TestCase("x\\b0795550101 und x\\f+41 79 555 01 01", "555")]
    [TestCase("x\\u0020anna@example.net", "anna")]
    public void A_value_behind_a_backslash_is_found_in_both_readings(string text, string part)
    {
        var mask = new LlmMask([]);

        var masked = mask.Mask(text);

        masked.ShouldNotContain(part);
        mask.Restore(masked).ShouldBe(text);
    }

    [TestCase("{\"t\":\"x\\nanna@example.net\"}", "{\"t\":\"x\\nXMAIL-0001\"}")]
    [TestCase("{\"t\":\"x\\u00201234567890\"}", "{\"t\":\"x\\u0020XREF-0001\"}")]
    public void An_escape_in_front_of_a_value_stays_whole(string text, string expected) =>
        new LlmMask([]).Mask(text).ShouldBe(expected);

    [Test]
    public void What_another_value_leaves_of_a_given_one_is_replaced_too()
    {
        var mask = new LlmMask([new(LlmMaskKind.Reference, "Muster AG, www.muster.ch")]);
        const string Text = "An Muster AG, www.muster.ch senden";

        var masked = mask.Mask(Text);

        masked.ShouldNotContain("uster");
        mask.Restore(masked).ShouldBe(Text);
    }

    [Test]
    public void The_longer_of_two_given_values_wins_and_each_keeps_its_number()
    {
        var mask = new LlmMask([new(LlmMaskKind.Reference, "AB-12"), new(LlmMaskKind.Reference, "AB-12 Muster/Nord")]);

        mask.Mask("AB-12 Muster/Nord und AB-12").ShouldBe("XREF-0002 und XREF-0001");
    }

    [TestCase("Das Müller-Projekt")]
    [TestCase("Herr Müller-Meier")]
    [TestCase("Peter-Müller und Projekt-Müllers Plan")]
    [TestCase("peter-müller und peter müller-projekt")]
    [TestCase("Müller\u2011Projekt")]
    public void A_name_joined_to_another_word_by_a_hyphen_is_replaced(string text)
    {
        var mask = new LlmMask([Name("Peter Müller")]);

        var masked = mask.Mask(text);

        masked.ShouldNotContain("üller");
        masked.ShouldNotContain("eter");
        mask.Restore(masked).ShouldBe(text);
    }

    [TestCase("Anna Müller-Lüdenscheidt", "XNAME-0001")]
    [TestCase("Müller-Lüdenscheidt", "XNAME-0001B")]
    [TestCase("Frau Müller", "Frau XNAME-0001C")]
    [TestCase("Frau Lüdenscheidt", "Frau XNAME-0001D")]
    [TestCase("anna müller lüdenscheidt", "XNAME-0002")]
    public void A_name_with_a_hyphen_stays_whole_first_and_its_halves_count_as_words(string text, string expected)
    {
        var mask = new LlmMask([Name("Anna Müller-Lüdenscheidt")]);

        mask.Mask(text).ShouldBe(expected);
        mask.Restore(expected).ShouldBe(text);
    }

    [Test]
    public void A_single_name_with_a_hyphen_gives_no_halves() =>
        new LlmMask([Name("Garten-Verein")]).Mask("Garten, Verein, Garten-Verein").ShouldBe("Garten, Verein, XNAME-0001");

    [TestCase("xname-0099")]
    [TestCase("Xname 0099")]
    [TestCase("XNAME-99")]
    [TestCase("Xname_0099")]
    [TestCase("xname 0099")]
    [TestCase("XNAME-001")]
    [TestCase("xname-1")]
    [TestCase("XNAME 001")]
    public void An_invented_code_in_another_form_is_withheld_and_counted(string code)
    {
        var mask = new LlmMask([Name("Anna")]);

        mask.Restore($"Gruss an {code}!", out var unknown).ShouldBe("Gruss an […]!");
        unknown.ShouldBe(1);
    }

    [Test]
    public void Foreign_text_that_looks_like_a_short_code_comes_back_and_is_not_counted()
    {
        var mask = new LlmMask([Name("Anna")]);
        const string Text = "Siehe XNAME-001 und xname-0099.";

        mask.Restore(mask.Mask(Text), out var unknown).ShouldBe(Text);
        unknown.ShouldBe(0);
    }

    [Test]
    public void A_name_over_two_lines_comes_back_on_one_and_keeps_json_whole()
    {
        var mask = new LlmMask([Name("Anna Muster")]);

        mask.Mask("Anna\nMuster").ShouldBe("XNAME-0001");
        JsonSerializer.Deserialize<string>(mask.Restore("\"XNAME-0001\"")).ShouldBe("Anna Muster");
    }

    [Test]
    public void Mixed_text_comes_back_unchanged_and_no_value_is_left()
    {
        string[] values = ["Anna", "Müller", Phone, Mail, Iban, Street, "8999", "https://example.net/a?b=1"];
        string[] between = [" ", ", ", ". ", "\n", " (", ") ", " – ", ": ", " \"", "\" ", " und ", " 12 ", " NAME-0001 "];
        var random = new Random(7);
        for (var run = 0; run < 500; run++)
        {
            var text = string.Concat(Enumerable.Range(0, 12).Select(_ => between[random.Next(between.Length)] + values[random.Next(values.Length)])) + " ";
            var mask = new LlmMask([Name("Anna"), Name("Müller"), new(LlmMaskKind.Address, "8999")]);
            var json = JsonSerializer.Serialize(text, Relaxed);

            var masked = mask.Mask(json);

            values.ShouldAllBe(value => !masked.Contains(value), text);
            mask.Restore(masked).ShouldBe(json);
        }
    }

    [Test]
    public void Mixed_text_with_backslashes_and_hyphens_comes_back_unchanged_and_no_value_is_left()
    {
        string[] values = ["tom", "bruno", "Müller", "nora@example.net", "079.555.01.01", "0795550101", Iban, "Seeweg 3", "4111 1111 1111 1111"];
        string[] between = ["\\", " \\", " x\\\\", "\n", " ", ", ", " \\n", " KW12 ", ": ", " – ", " (", " \\t\\", " und "];
        var random = new Random(11);
        for (var run = 0; run < 500; run++)
        {
            var text = string.Concat(Enumerable.Range(0, 10).Select(_ => between[random.Next(between.Length)] + values[random.Next(values.Length)])) + "-Ende";
            var mask = new LlmMask([Name("tom"), Name("bruno"), Name("Peter Müller")]);

            var masked = mask.Mask(text);

            values.ShouldAllBe(value => !masked.Contains(value), text);
            mask.Restore(masked, out var unknown).ShouldBe(text);
            unknown.ShouldBe(0, text);
        }
    }

    [Test]
    public void No_printed_form_holds_a_value()
    {
        Name("Anna").ToString().ShouldNotContain("Anna");
        new LlmMask([Name("Anna")]).ToString()!.ShouldNotContain("Anna");
    }
}
