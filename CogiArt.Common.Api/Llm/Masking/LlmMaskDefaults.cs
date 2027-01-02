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
    internal const char GenitiveCapital = 'S';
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

    internal const int EarliestYear = 1900;
    internal const int LatestYear = 2100;

    /// <summary>Right in front of a given postcode: a currency. In doubt the figures are the postcode.</summary>
    internal const string NoAmountBefore = @"(?<!(?:(?<![\p{L}\p{N}])(?:chf|s?fr\.|eur|usd)|[€$])[ \t]*)";

    /// <summary>Right in front of a given postcode that can be a year: the words for one.</summary>
    internal const string NoYearBefore = @"(?<!(?<![\p{L}\p{N}])(?:im jahre?|in the year|en l['’]an|nell['’]anno)[ \t]+)";

    /// <summary>
    /// Right behind a given postcode: two decimals, the dash of a round sum or a currency; «Fr.» in front of a capital is a person.
    /// </summary>
    internal const string NoAmountBehind =
        @"(?!\.[-–]|[.,]\d{2}(?![.,]?\d)|[ \t]*(?:[€$]|s?fr\.(?!\s*(?-i:\p{Lu}))|(?:chf|franken|francs?|franchi|euros?|eur)(?![\p{L}\p{N}])))";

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
