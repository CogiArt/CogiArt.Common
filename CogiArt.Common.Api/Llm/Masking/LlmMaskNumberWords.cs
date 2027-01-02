// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The pattern of a postcode as figures, also with spaces between them where no other figure stands beside (8 4 0 0, 84 00), and as it is spoken: figure by figure in German, English, French and Italian, and in German also
/// in pairs (fünfundfünfzig neunundneunzig) and with its thousands (fünftausendfünfhundertneunundneunzig).
/// </summary>
internal static class LlmMaskNumberWords
{
    private const string Between = @"[\s,\-]+";
    private const string Joined = @"[\s\-]*";
    private const string AtMostOneSpace = "[ ]?";
    private const string NoFigureBefore = @"(?<!\d[\s.,/'’\-]?)";
    private const string NoFigureBehind = @"(?![\s.,/'’\-]?\d)";
    private const string GermanThousand = "tausend";
    private const string GermanHundred = "hundert";
    private const string GermanAnd = "und";
    private const int Ten = 10;
    private const int Twenty = 20;
    private const int Hundred = 100;
    private const int Thousand = 1000;
    private const int PairedLength = 4;

    private static readonly string[] German =
    [
        "null", "ein", "zwei", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun", "zehn", "elf", "zwölf", "dreizehn", "vierzehn",
        "fünfzehn", "sechzehn", "siebzehn", "achtzehn", "neunzehn",
    ];

    private static readonly string[] GermanTens = ["", "", "zwanzig", "drei(?:ss|ß)ig", "vierzig", "fünfzig", "sechzig", "siebzig", "achtzig", "neunzig"];

    private static readonly string[][] Figures =
    [
        ["null", "eins", "(?:zwei|zwo)", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun"],
        ["(?:zero|oh)", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"],
        ["zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf"],
        ["zero", "uno", "due", "tre", "quattro", "cinque", "sei", "sette", "otto", "nove"],
    ];

    /// <param name="postcode">ASCII figures only</param>
    internal static string Pattern(string postcode)
    {
        var forms = new List<string> { postcode, NoFigureBefore + string.Join(AtMostOneSpace, postcode.ToCharArray()) + NoFigureBehind };
        forms.AddRange(Figures.Select(words => string.Join(Between, postcode.Select(figure => words[figure - '0']))));
        if (postcode.Length == PairedLength && postcode[0] != '0')
        {
            var number = int.Parse(postcode, System.Globalization.CultureInfo.InvariantCulture);
            forms.Add(GermanPair(number / Hundred) + Between + (number % Hundred < Ten ? German[0] + Between : string.Empty) + GermanPair(number % Hundred));
            forms.Add(GermanWhole(number));
        }

        return $"(?:{string.Join('|', forms)})";
    }

    private static string GermanWhole(int number)
    {
        var hundreds = number % Thousand / Hundred;
        var rest = number % Hundred;
        return German[number / Thousand] + Joined + GermanThousand
            + (hundreds > 0 ? Joined + German[hundreds] + Joined + GermanHundred : string.Empty)
            + (rest > 0 ? $"{Joined}(?:{GermanAnd}{Joined})?{GermanPair(rest)}" : string.Empty);
    }

    private static string GermanPair(int number) => number switch
    {
        0 => German[0],
        1 => Figures[0][1],
        < Twenty => German[number],
        _ when number % Ten == 0 => GermanTens[number / Ten],
        _ => German[number % Ten] + GermanAnd + GermanTens[number / Ten],
    };
}
