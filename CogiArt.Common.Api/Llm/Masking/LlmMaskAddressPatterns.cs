// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Finds postal addresses by their shape: a street with its house number, and a postcode where its surroundings say that it is one. A
/// street counts on its own when its word says so (Hauptstrasse 5, rue de la Gare 12), and with a house number of up to three
/// digits also Seeweg, Dorfplatz, Steinrain or Via Roma, but not a word that is no street (Umweg, Parkplatz, Via Teams); words that also mean other
/// things (Bahnhof, Ring) count only in front of a postcode and a place. A postcode counts after a street, with a country letter (CH-8000 Zürich) or
/// after a label (PLZ 8000). The house number may carry its word (Nr. 7). The place itself stays readable, and so do times and distances behind a street.
/// </summary>
internal static partial class LlmMaskAddressPatterns
{
    private const string StreetGroup = "street";
    private const string PostcodeGroup = "postcode";

    private const string Start = @"(?<![\p{L}\p{N}])";
    private const string NoQuantity = @"(?!\d+(?:[.:,]\d|[ ]?(?:Uhr|h|km|m|Min|Minuten|Meter|Stunden|Prozent|CHF|Fr|EUR|heures|minuti|ore)(?![\p{L}\p{N}])|[ ]?[%€]))";
    private const string NumberWord = @"(?:(?i:Nr|No|n°|nº|n)\.?[ ]?(?=\d))?";
    private const string HouseNumber = NumberWord + NoQuantity + @"\d{1,4}(?:[ ]?[a-zA-Z](?![\p{L}\p{N}]))?(?:[\-/]\d{1,4}[a-zA-Z]?)?(?![\p{L}\p{N}])";

    private const string GermanStreet =
        @"(?:\p{Lu}[\p{L}\-]{0,60}(?i:strasse|straße|gasse|allee|str\.?)|\p{Lu}[\p{L}\-]{1,60}[ ](?:Strasse|Straße|Gasse|Allee))";

    private const string FrenchStreet =
        @"(?i:rue|ruelle|route|avenue|chemin|boulevard|impasse)(?:[ ](?:(?:de|du|des|la|le|les|aux|au|sur)[ ]){0,3}(?:[ldLD]['’])?\p{Lu}[\p{L}\-'’]{0,60}){1,4}";

    private const string WeakStreet =
        @"(?:\p{Lu}[\p{L}\-]{0,60}(?:weg|platz|ring|rain|matte?|hof|feld|halde|berg|acker|graben|steig|ufer|damm|markt|park)"
        + @"|Postfach|(?i:case[ ]postale|casella[ ]postale|route)(?:[ ](?:(?:de|du|des|la|le|les)[ ]){0,3}\p{Lu}[\p{L}\-'’]{0,60}){0,3}"
        + @"|(?:Via|Viale|Piazza|Corso|Vicolo)(?:[ ](?:(?:di|dei|del|della|delle|al|alla)[ ]){0,2}\p{Lu}[\p{L}\-'’]{0,60}){1,3})";

    private const string OtherPlace =
        @"(?:arbeits|park|sitz|steh|stell|spiel|schlaf|zelt|camping|tennis|golf|listen|tabellen|start|lande|ausbildungs|studien|kita|krippen"
        + @"|fenster|gang|speicher|bau|übungs|rast|grill|pflege|praktikums|betreuungs|therapie|liege|büro|garagen|abstell|ehren|tages|flug)-?platz";

    private const string OtherWay =
        @"(?:\b(?:um|hin|rück|heim|aus|ab|irr)|arbeits|dienst|rechts|verkehrs|liefer|vertriebs|flucht|rettungs|lösungs|bildungs|anfahrts)-?weg";

    private const string OtherRain = @"(?:\b(?:[bdgt]|st|sp|ter|ref|ent|uk|bah))rain";

    private const string NoMeans =
        @"(?![ ](?i:teams|zoom|fax|(?:e-?)?mail|telefon|whatsapp|signal|telegram|sms|post|sbb|app|link)(?![\p{L}\p{N}]))";

    private const string LoneStreet =
        @"(?:\p{Lu}[\p{L}\-]{1,60}(?i:weg|platz|rain)(?<!(?i:" + OtherPlace + "|" + OtherWay + "|" + OtherRain + "))"
        + "|(?:Via" + NoMeans + @"|Viale|Piazza)(?:[ ](?:(?:di|dei|del|della|delle|al|alla)[ ]){0,2}\p{Lu}[\p{L}\-'’]{0,60}){1,3})";

    private const string LoneHouseNumber = NumberWord + NoQuantity + @"\d{1,3}(?:[ ]?[a-zA-Z](?![\p{L}\p{N}]))?(?:[\-/]\d{1,3}[a-zA-Z]?)?(?![\p{L}\p{N}])";

    private const string Country = @"(?:(?:CH|FL|LI|DE?|AT|FR?|IT?)-)?";
    private const string Postcode = @"(?<postcode>\d{4,5})(?=[ ]{1,2}\p{Lu}\p{L})";
    private const string LineOrComma = @"[ \t]*(?:,[ \t]*(?:\r?\n)?|\r?\n)[ \t]*";

    /// <param name="text">The text to look through</param>
    internal static IEnumerable<LlmMaskMatch> Find(string text) =>
        StrongStreet().Matches(text)
            .Concat(WeakStreetBeforePlace().Matches(text))
            .Concat(StreetWithoutPlace().Matches(text))
            .Concat(MarkedPostcode().Matches(text))
            .SelectMany(Values);

    private static IEnumerable<LlmMaskMatch> Values(Match match)
    {
        foreach (var name in new[] { StreetGroup, PostcodeGroup })
        {
            if (match.Groups[name] is { Success: true } group)
            {
                yield return new LlmMaskMatch(LlmMaskKind.Address, group.Index, group.Length);
            }
        }
    }

    [GeneratedRegex(
        Start + "(?<street>(?:" + GermanStreet + @"[ ]{1,2}|" + FrenchStreet + @",?[ ])" + HouseNumber + @"|\d{1,4}(?:[ ]?(?:bis|ter))?,?[ ]" + FrenchStreet + ")"
        + "(?:(?:" + LineOrComma + "|[ ])" + Country + Postcode + ")?",
        RegexOptions.CultureInvariant)]
    private static partial Regex StrongStreet();

    [GeneratedRegex(
        Start + "(?<street>" + WeakStreet + @",?[ ]{1,2}" + HouseNumber + ")" + LineOrComma + Country + Postcode, RegexOptions.CultureInvariant)]
    private static partial Regex WeakStreetBeforePlace();

    [GeneratedRegex(Start + "(?<street>" + LoneStreet + @",?[ ]{1,2}" + LoneHouseNumber + ")", RegexOptions.CultureInvariant)]
    private static partial Regex StreetWithoutPlace();

    [GeneratedRegex(
        Start + @"(?:(?:CH|FL|LI)-(?<postcode>\d{4})(?=[ ]{1,2}\p{Lu}\p{L})|(?:DE?|FR?|IT?)-(?<postcode>\d{5})(?=[ ]{1,2}\p{Lu}\p{L})"
        + @"|(?:PLZ|Postleitzahl|NPA)[: ]{1,2}(?<postcode>\d{4,5})(?!\d))",
        RegexOptions.CultureInvariant)]
    private static partial Regex MarkedPostcode();
}
