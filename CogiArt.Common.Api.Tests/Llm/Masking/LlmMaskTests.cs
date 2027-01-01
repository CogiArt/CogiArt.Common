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
        mask.WroteCodes.ShouldBeTrue();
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

    [TestCase("ANNA")]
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

        mask.Restore($"Gruss an {code}!").ShouldBe("Gruss an Anna!");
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
        mask.WroteCodes.ShouldBeFalse();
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
    public void No_printed_form_holds_a_value()
    {
        Name("Anna").ToString().ShouldNotContain("Anna");
        new LlmMask([Name("Anna")]).ToString()!.ShouldNotContain("Anna");
    }
}
