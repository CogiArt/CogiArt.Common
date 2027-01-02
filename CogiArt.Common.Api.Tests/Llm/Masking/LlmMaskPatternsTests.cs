// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Llm.Masking;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>
/// The pattern rules without a dictionary: which values become codes (mail, phone, url, IBAN, AHV, reference numbers, card numbers) and
/// which ordinary text stays as it is (dates, amounts, times, short numbers).
/// </summary>
[TestFixture]
public class LlmMaskPatternsTests
{
    private const int LongTextChars = 100_000;
    private const int LongTextMilliseconds = 5_000;

    [Test]
    public void Mail_phone_url_iban_ahv_and_reference_numbers_become_codes()
    {
        const string text =
            "Write to anna@example.net or call +41 44 123 45 67, see https://example.org/a?b=1 and www.example.com. " +
            "IBAN CH93 0076 2011 6238 5295 7, AHV 756.1234.5678.97, ref 123456789012.";

        Forward(text).ShouldBe(
            "Write to XMAIL-0001 or call XTEL-0001, see XURL-0001 and XURL-0002. IBAN XIBAN-0001, AHV XAHV-0001, ref XREF-0001.");
    }

    [Test]
    public void Dates_amounts_times_and_short_numbers_stay()
    {
        const string text =
            "Deadline 2026-12-01 or 01.12.2026, CHF 1'250.50, at 12:30, invoice 4711, +5 % more, 01/12/2026 - 05/12/2026, id 20261201.";

        Forward(text).ShouldBe(text);
    }

    [Test]
    public void The_same_value_gets_the_same_code_and_each_kind_counts_by_itself()
    {
        Forward("a@example.net b@example.net a@example.net 0791234567, 0791234568").ShouldBe("XMAIL-0001 XMAIL-0002 XMAIL-0001 XTEL-0001, XTEL-0002");
    }

    [Test]
    public void A_mail_address_inside_a_url_is_part_of_the_url()
    {
        Forward("open https://example.org/unsub?e=anna@example.net now").ShouldBe("open XURL-0001 now");
    }

    [Test]
    public void An_iban_without_a_valid_checksum_is_not_taken_for_one()
    {
        Forward("CH00 0076 2011 6238 5295 7").ShouldNotContain("XIBAN-");
    }

    [Test]
    public void An_iban_stops_before_the_next_word()
    {
        Forward("pay CH93 0076 2011 6238 5295 7 until Friday").ShouldBe("pay XIBAN-0001 until Friday");
    }

    [Test]
    public void A_card_number_with_a_valid_luhn_sum_is_a_reference_and_one_without_is_not()
    {
        Forward("card 4111 1111 1111 1111 ok").ShouldBe("card XREF-0001 ok");
        Forward("card 4111 1111 1111 1112 ok").ShouldBe("card 4111 1111 1111 1112 ok");
    }

    [Test]
    public void A_swiss_phone_with_a_slash_is_a_phone_and_a_date_range_is_not()
    {
        Forward("call 044/123 45 67 today").ShouldBe("call XTEL-0001 today");
        Forward("from 01-12-2026 - 05-12-2026").ShouldBe("from 01-12-2026 - 05-12-2026");
    }

    [Test]
    public void A_phone_without_the_leading_zero_or_plus_and_with_less_than_nine_digits_stays()
    {
        Forward("room 12 34 56 78").ShouldBe("room 12 34 56 78");
        Forward("short 044 123 45").ShouldBe("short 044 123 45");
    }

    [Test]
    public void Trailing_punctuation_is_not_part_of_a_url()
    {
        Forward("see (https://example.org/x), and www.example.com/a!").ShouldBe("see (XURL-0001), and XURL-0002!");
    }

    [TestCase("Tel:079 123 45 67", "Tel:XTEL-0001")]
    [TestCase("Mobile:+41 79 123 45 67", "Mobile:XTEL-0001")]
    [TestCase("Tel.: 079 123 45 67 oder Fax:044 123 45 67", "Tel.: XTEL-0001 oder Fax:XTEL-0002")]
    [TestCase("(Tel:0791234567)", "(Tel:XTEL-0001)")]
    public void A_phone_after_a_label_with_a_colon_is_a_phone(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("at 10:0123456789")]
    [TestCase("ratio 3:0123456789")]
    [TestCase("time 12:30:45 and 2026-12-01 08:00:00")]
    [TestCase("range 0123-456 and 12:30")]
    [TestCase("sum CHF 1'250.50, 4711, +5 %")]
    public void A_colon_after_a_digit_still_keeps_a_number_from_being_a_phone(string text)
    {
        Forward(text).ShouldNotContain("XTEL-");
    }

    [TestCase("bis KW12 auf DE89 3704 0044 0532 0130 00 bitte", "bis KW12 auf XIBAN-0001 bitte")]
    [TestCase("Ref AB12 CH93 0076 2011 6238 5295 7", "Ref AB12 XIBAN-0001")]
    [TestCase("CH93 0076 2011 6238 5295 7 oder DE89 3704 0044 0532 0130 00", "XIBAN-0001 oder XIBAN-0002")]
    [TestCase("bis KW12 auf DE89370400440532013000", "bis KW12 auf XIBAN-0001")]
    [TestCase("bis KW55 auf DE89 3704 0044 0532 0130 00", "bis XIBAN-0001")]
    public void An_iban_behind_a_word_that_starts_like_one_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("079.123.45.67", "XTEL-0001")]
    [TestCase("Tel. 044.123.45.67.", "Tel. XTEL-0001.")]
    [TestCase("Tel:079.123.45.67, abends", "Tel:XTEL-0001, abends")]
    [TestCase("+41 79.123.45.67", "XTEL-0001")]
    [TestCase("+41.79.123.45.67", "XTEL-0001")]
    [TestCase("(079) 123.45.67", "(XTEL-0001")]
    [TestCase("01.23.45.67.89", "XTEL-0001")]
    [TestCase("079.1234567", "XTEL-0001")]
    [TestCase("am 05.01.2027 079.123.45.67", "am 05.01.2027 XTEL-0001")]
    [TestCase("079.123.45.67 01.12.2026", "XTEL-0001 01.12.2026")]
    [TestCase("079.123.45.67 079.765.43.21", "XTEL-0001")]
    [TestCase("12 079 123 45 67", "12 XTEL-0001")]
    [TestCase("044/123 45 67 756.1234.5678.97", "XTEL-0001 XAHV-0001")]
    public void A_phone_with_dots_is_a_phone(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("044 123 45 67: bitte anrufen", "XTEL-0001: bitte anrufen")]
    [TestCase("079 123 45 67-Fax", "XTEL-0001-Fax")]
    [TestCase("079 123 45 67/68", "XTEL-0001")]
    [TestCase("079 123 45 67/Büro", "XTEL-0001/Büro")]
    [TestCase("+41 44 123 45 67: Zentrale", "XTEL-0001: Zentrale")]
    [TestCase("079 123 45 67_neu", "XTEL-0001_neu")]
    public void A_sign_right_behind_a_phone_does_not_hide_it(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("044 123 45 67 08:00-12:00 Uhr", "XTEL-0001 08:00-12:00 Uhr")]
    [TestCase("044 123 45 67 14:30 an", "XTEL-0001 14:30 an")]
    [TestCase("+41 44 123 45 67 08:15", "XTEL-0001 08:15")]
    [TestCase("044 123 45 67 - 08:00", "XTEL-0001 - 08:00")]
    [TestCase("044 123 45 67 8.00-12.00 Uhr", "XTEL-0001 8.00-12.00 Uhr")]
    [TestCase("044 123 45 67 8h30", "XTEL-0001 8h30")]
    [TestCase("044 123 45 67 8.00 Uhr", "XTEL-0001 8.00 Uhr")]
    [TestCase("044 123 45 67 8.30h", "XTEL-0001 8.30h")]
    [TestCase("044 123 45 67 8.00 - 12.00", "XTEL-0001 8.00 - 12.00")]
    [TestCase("0041 79 123 12.34", "XTEL-0001")]
    [TestCase("0041 44 123 12.34", "XTEL-0001")]
    [TestCase("+49 301 2345 10.15", "XTEL-0001")]
    [TestCase("+41 79 12.12.12 14:30", "XTEL-0001 14:30")]
    [TestCase("044 123 45 67:30", "XTEL-0001:30")]
    [TestCase("+41 44 12.30 45 67 89", "XTEL-0001")]
    public void A_time_behind_a_phone_is_no_part_of_it(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("Tel. 044 123 45 67 und ")]
    [TestCase("044 123 45 67 08:00-12:00 ")]
    [TestCase("08.15 09.30 ")]
    [TestCase("08.15-09.30 ")]
    [TestCase("01 02 03 ")]
    [TestCase("4111 1111 1111 1112 ")]
    public void A_long_text_full_of_numbers_stays_under_the_limit(string piece)
    {
        var text = string.Concat(Enumerable.Repeat(piece, LongTextChars / piece.Length));
        var pass = Stopwatch.StartNew();

        Forward(text);

        pass.ElapsedMilliseconds.ShouldBeLessThan(LongTextMilliseconds);
    }

    [TestCase("079 123 45 67Fax", "XTEL-0001Fax")]
    [TestCase("+41 44 123 45 67Büro", "XTEL-0001Büro")]
    [TestCase("044.123.45.67abends", "XTEL-0001abends")]
    public void A_phone_right_in_front_of_a_letter_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("+41 79 12.12.12", "XTEL-0001")]
    [TestCase("0041 79 12.12.12", "XTEL-0001")]
    [TestCase("+41 79 123 45 67 01.12.2026", "XTEL-0001 01.12.2026")]
    [TestCase("+41 79 12.12.12 01.12.2026", "XTEL-0001 01.12.2026")]
    [TestCase("079 12.12.2026", "079 12.12.2026")]
    public void With_a_country_code_a_phone_wins_over_a_date(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("2027 4111 1111 1111 1111", "2027 XREF-0001")]
    [TestCase("4111 1111 1111 1111 2027", "XREF-0001 2027")]
    [TestCase("4111-1111-1111-1111", "XREF-0001")]
    [TestCase("3782 822463 10005", "XREF-0001")]
    [TestCase("4111 1111 1111 1111 5500 0000 0000 0004", "XREF-0001 XREF-0002")]
    public void A_card_number_next_to_other_groups_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("01234567-8901-4123-8123-0123456789ab")]
    public void An_id_is_not_cut_up_as_a_phone(string text)
    {
        Forward(text).ShouldNotContain("XTEL-");
    }

    [TestCase("01.12.2026 - 05.12.2026")]
    [TestCase("01.12.2026 08.30")]
    [TestCase("01.12.26 - 05.12.26, 01.12. 02.12. 03.12.")]
    [TestCase("08.15 09.30 10.45 11.00")]
    [TestCase("08.15 09.30 10.45 11.00 12")]
    [TestCase("08.15-09.30 / 10.00-11.30")]
    [TestCase("Version 1.2.3, 0.1234567, 10.0.0.1, 192.168.100.200")]
    [TestCase("CHF 1.250.000.50, 05.50 1200.00 300.25")]
    public void Dates_times_amounts_and_versions_with_dots_are_no_phone(string text)
    {
        Forward(text).ShouldBe(text);
    }

    [Test]
    public void A_very_long_web_address_is_replaced_whole() =>
        Forward($"https://example.net/{new string('a', 5000)} ok").ShouldBe("XURL-0001 ok");

    [TestCase("jürg.meier@example.net", "XMAIL-0001")]
    [TestCase("info@exämple.org", "XMAIL-0001")]
    [TestCase("Write to Zoë.Müller@exämple.org.", "Write to XMAIL-0001.")]
    [TestCase("anna@example.net", "XMAIL-0001")]
    [TestCase("anna@example.net-Adresse", "XMAIL-0001-Adresse")]
    [TestCase("anna@shop-example.co-op.net", "XMAIL-0001")]
    public void A_mail_address_may_hold_letters_of_any_script(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("See example.com/pfad now", "See XURL-0001 now")]
    [TestCase("go to shop.example.co.uk/a/b?c=1.", "go to XURL-0001.")]
    [TestCase("(exämple.org/seite)", "(XURL-0001)")]
    public void A_web_address_without_a_scheme_is_found_when_it_has_a_path(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("see report.pdf and notes.txt")]
    [TestCase("version 1.2.3 and 1.5/2.0 and and/or")]
    [TestCase("e.g. this/that, i.e. so, km/h, 24/7")]
    [TestCase("file report.pdf, example.com alone")]
    [TestCase("mail anna@example.com/x")]
    public void Names_of_files_numbers_and_words_are_not_taken_for_a_web_address(string text)
    {
        Forward(text).ShouldNotContain("XURL-");
    }

    [Test]
    public void The_pattern_match_prints_no_text()
    {
        var matches = LlmMaskPatterns.Find("secret@example.net");

        matches.ShouldHaveSingleItem().ToString().ShouldNotContain("secret");
    }

    private static string Forward(string text) => new LlmMask([]).Mask(text);
}
