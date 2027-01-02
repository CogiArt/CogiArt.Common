// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using CogiArt.Common.Api.Llm.Masking;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

/// <summary>
/// Streets with a house number, postcodes that their surroundings mark as such, and AHV numbers in every spelling become codes, while
/// amounts, years, times and ordinary words next to a number stay readable. All addresses and numbers are invented.
/// </summary>
[TestFixture]
public class LlmMaskAddressPatternsTests
{
    private const int LongTextRepeats = 4000;
    private const int MaxPassMilliseconds = 2000;

    [TestCase("Hauptstrasse 5", "XADDR-0001")]
    [TestCase("Komm an die Musterstraße 12a, bitte.", "Komm an die XADDR-0001, bitte.")]
    [TestCase("Alte Gasse 3", "XADDR-0001")]
    [TestCase("Bahnhofstr. 7 im Hof", "XADDR-0001 im Hof")]
    [TestCase("12, rue de la Gare", "XADDR-0001")]
    [TestCase("rue de la Gare 12", "XADDR-0001")]
    [TestCase("Hauptstrasse 5, 8000 Zürich", "XADDR-0001, XADDR-0002 Zürich")]
    [TestCase("Hauptstrasse 5\n8000 Zürich", "XADDR-0001\nXADDR-0002 Zürich")]
    [TestCase("Seeweg 3, 8000 Zürich", "XADDR-0001, XADDR-0002 Zürich")]
    [TestCase("Via Nuova 4, 6900 Lugano", "XADDR-0001, XADDR-0002 Lugano")]
    [TestCase("Seeweg 3", "XADDR-0001")]
    [TestCase("Seeweg Nr. 7", "XADDR-0001")]
    [TestCase("Ich wohne Hauptstrasse Nr 12a.", "Ich wohne XADDR-0001.")]
    [TestCase("Via Roma n. 7", "XADDR-0001")]
    [TestCase("rue de la Gare no 12", "XADDR-0001")]
    [TestCase("Ich wohne am Dorfplatz 12a.", "Ich wohne am XADDR-0001.")]
    [TestCase("Steinrain 5", "XADDR-0001")]
    [TestCase("Brückweg 7, Rathausweg 8", "XADDR-0001, XADDR-0002")]
    [TestCase("Via Roma 3", "XADDR-0001")]
    [TestCase("Viale dei Pini 14", "XADDR-0001")]
    [TestCase("Via Posta 3, Via Mailand 2", "XADDR-0001, XADDR-0002")]
    [TestCase("Piazza Grande 5", "XADDR-0001")]
    [TestCase("Rue du Lac 5", "XADDR-0001")]
    [TestCase("Route de Berne 12", "XADDR-0001")]
    [TestCase("12, route de Berne", "XADDR-0001")]
    [TestCase("Avenue Blanche 9, Chemin Vert 2", "XADDR-0001, XADDR-0002")]
    [TestCase("CH-8000 Zürich", "CH-XADDR-0001 Zürich")]
    [TestCase("PLZ 8000", "PLZ XADDR-0001")]
    public void An_address_becomes_a_code_and_the_place_stays(string text, string expected) => Forward(text).ShouldBe(expected);

    [TestCase("Im Jahr 2026 Zahlen und 1500 Franken")]
    [TestCase("Wir haben 4000 Kunden, 2027 Januar")]
    [TestCase("Weg 3 ist gesperrt, Platz 12 ist frei")]
    [TestCase("Der Umweg 3 lohnt sich, Seite 12")]
    [TestCase("Bahnhof 3, Hering 2, Bauernhof 4")]
    [TestCase("Via Teams 3, Via Fax 2, Via Mail 2, Via E-Mail 4, Via SBB 12")]
    [TestCase("Arbeitsplatz 4, Besucherparkplatz 12, Sitzplatz 7, Stellplatz 9, Parkplatz 3")]
    [TestCase("Umweg 3, Heimweg 2, Ausweg 1, Arbeitsweg 20")]
    [TestCase("Train 12, Terrain 3, Bahrain 2")]
    [TestCase("Route 66, Via 3, Dorfplatz 2026, Seeweg 3 km")]
    [TestCase("Umweg Nr. 3, Parkplatz Nr. 7, Arbeitsweg Nr. 2, Seeweg Nr. 3 km")]
    [TestCase("An der Hauptstrasse 15 Minuten warten")]
    [TestCase("Hauptstrasse 14:30 Uhr")]
    [TestCase("Hauptstrasse 14 Uhr")]
    [TestCase("Halle 4, Gate 12, Zimmer 305")]
    [TestCase("Rechnung 8000 vom Montag")]
    public void Amounts_years_times_and_numbered_things_stay(string text) => Forward(text).ShouldBe(text);

    [TestCase("756.1234.5678.97")]
    [TestCase("7561234567897")]
    [TestCase("756 1234 5678 97")]
    [TestCase("756-1234-5678-97")]
    public void An_ahv_number_is_found_in_every_spelling(string number) => Forward("AHV: " + number).ShouldBe("AHV: XAHV-0001");

    [Test]
    public void Thirteen_digits_without_the_check_digit_are_no_ahv_number()
    {
        Forward("7561234567890").ShouldNotContain("XAHV-");
        Forward("756 1234 5678 90").ShouldNotContain("XAHV-");
    }

    [Test]
    public void A_masked_address_is_not_found_again()
    {
        var masked = Forward("Hauptstrasse 5, 8000 Zürich, CH-3000 Bern, PLZ 9000");

        LlmMaskPatterns.Find(masked).ShouldBeEmpty();
    }

    [TestCase("rue De La Gare ")]
    [TestCase("rue de ")]
    [TestCase("Haupt-Strasse ")]
    [TestCase("Via Di Nuova ")]
    [TestCase("strasse")]
    [TestCase("12 rue ")]
    public void A_long_hostile_text_stays_under_the_limit(string piece)
    {
        var text = new StringBuilder().Insert(0, piece, LongTextRepeats).ToString();
        var pass = Stopwatch.StartNew();

        Forward(text);

        pass.ElapsedMilliseconds.ShouldBeLessThan(MaxPassMilliseconds);
    }

    private static string Forward(string text) => new LlmMask([]).Mask(text);
}
