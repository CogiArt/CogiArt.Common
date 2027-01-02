// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The fixed values of the masking: the shape of a code (X, its kind, a hyphen, at least four digits and for one word of a name a capital
/// letter before X, so that the next code is not read into it), the explanation the model gets, the limits of the matchers and the texts of a refused request.
/// </summary>
internal static class LlmMaskDefaults
{
    internal const string KindAlternation = "NAME|MAIL|TEL|URL|IBAN|AHV|REF|ADDR";
    internal const char CodeMark = 'X';
    internal const char CodeSeparator = '-';
    internal const char FirstWordLetter = 'A';
    internal const char LastWordLetter = 'W';
    internal const string OrdinalFormat = "D4";

    internal const int MaxNameWords = 4;
    internal const int MinimumNameLetters = 2;
    internal const int MinimumFreeCaseLetters = 3;
    internal const int MinimumLiteralChars = 3;
    internal const int MinimumRestChars = 2;
    internal const int CodeDigits = 4;
    internal const int MaxEscapeDepth = 4;

    internal const int MinimumPhoneDigits = 9;
    internal const int MaximumPhoneDigits = 15;
    internal const int MinimumCardDigits = 13;
    internal const int MaximumCardDigits = 19;
    internal const int MinimumIbanLength = 15;
    internal const int MaximumIbanLength = 34;
    internal const int CompactDateLength = 8;
    internal const int CompactDateMinYear = 1900;
    internal const int CompactDateMaxYear = 2100;
    internal const string CompactDateFormat = "yyyyMMdd";

    internal const string Withheld = "[…]";

    internal const string ImageRefusedError = "The request carries an image, which cannot be masked. It was not sent.";
    internal const string ValuesUnknownError = "The values to mask are not known at the moment. The request was not sent.";
    internal const string NoStreamError = "A masked model does not stream.";

    internal const string Explanation =
        """
        Codes such as XNAME-0001, XMAIL-0001, XTEL-0002, XADDR-0001, XURL-0004, XIBAN-0001, XAHV-0001 or XREF-0005 stand for real names,
        addresses and numbers; XNAME-0003B is one word of the name XNAME-0003. Treat a code like the value it stands for and copy it
        exactly where you need it. Never invent, change, translate or explain a code, and never mention that there are codes.
        """;

    private const string Currency = @"(?:chf|s?fr\.?|eur|usd|gbp|franken|francs?|franchi|euros?|dollars?|dollari|pounds?|[€$£])";

    /// <summary>In front of a given postcode: no currency, no sign of a calculation, no decimal part and no word for a year.</summary>
    internal const string NoAmountBefore =
        @"(?<!\d[.,'’/-])(?<!(?:(?<![\p{L}\p{N}])" + Currency + @"|\d\s*[+*×÷=<>≈]|(?<!\p{L})(?:mal|times|fois|per|jahre?s?|seit|year|since|années?|an|depuis|en|anno|dal|nel"
        + @"|januar|februar|märz|april|mai|juni|juli|august|september|oktober|november|dezember|january|february|march|may|june|july|october|december"
        + @"|janvier|février|mars|avril|juin|juillet|août|septembre|octobre|novembre|décembre|gennaio|febbraio|marzo|aprile|maggio|giugno|luglio|agosto|settembre"
        + @"|ottobre|dicembre))\s*)";

    /// <summary>Behind a given postcode: no decimal part, no currency, no unit and no sign of a calculation.</summary>
    internal const string NoAmountBehind =
        @"(?!['’.,][\d–-]|\+\d|\s+\+\s|\s*(?:[*×÷=<>≈]\s*\d|[%€$£]|(?:" + Currency + @"|rappen|cents?|prozent|percent|pour cent|stück|stk|mal|times|fois|volte|km|m2|m²|kg|kwh|liter|litres?|litri"
        + @"|meter|metres?|metri|stunden|hours|heures|ore|personen|people|personnes|persone)(?![\p{L}\p{N}])))";

    internal static readonly FrozenSet<string> SmallNameWords = new[]
    {
        "von", "van", "vom", "der", "den", "die", "das", "de", "di", "da", "du", "del", "della", "dei", "des", "la", "le", "les", "zu", "zum",
        "zur", "und", "and", "the", "et", "e",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] KindNames = ["NAME", "MAIL", "TEL", "URL", "IBAN", "AHV", "REF", "ADDR"];

    /// <param name="kind">The kind of the value</param>
    /// <returns>The letters a code of this kind starts with</returns>
    internal static string PrefixOf(LlmMaskKind kind) => CodeMark + KindNames[(int)kind] + CodeSeparator;
}
