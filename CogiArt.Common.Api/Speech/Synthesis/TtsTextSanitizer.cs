// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Speech.Synthesis;

/// <summary>
/// Strips markdown formatting from an answer before text-to-speech synthesis so the voice reads the content instead of formatting
/// characters (e.g. "###" spoken as "Raute"): code fences, images and links (their labels stay), inline code, bold and italic,
/// headings, quotes, rules, list bullets, table separator rows and pipes; three or more line breaks shrink to two. Only clear markers
/// go: stars in a calculation or a path, a hyphen, star or quote sign at the start of a line with a digit or a currency sign, a plus and
/// code between fences on one line stay. The brackets behind a label count as an address only when they clearly hold one (a scheme, www., a relative
/// path, a path with an id, a query or an anchor, an anchor or query alone, or the name of a picture or page); anything else, like
/// "[Contract](No.3)" or "[80 CHF](/night/person)", is read as written.
/// </summary>
public static partial class TtsTextSanitizer
{
    private const string LineWithoutNumber = @"(?![^\n]*[\p{N}\p{Sc}])";

    private const string StarBoundary = @"(?<![^\s(„‚""'\p{Pi}\p{Pf}–—])(?:(?=\*+\p{L}\p{L})|(?<!(?:[\p{N})]|(?<!\p{L})\p{L})\s*))";

    private const string AfterStars = @"(?=$|\s|[)\]}""'…\-–—!\p{Pi}\p{Pf}]|[.,:;?](?![\p{L}\p{N}*]))";

    private const string AddressRest = @"[^)\s\[]*";

    private const string IdSegment = @"/(?:[0-9]+|(?i:[0-9a-f]{8}-[0-9a-f-]{27}))(?=[)/?#])";

    private const string AppPath = @"(?:/[a-z][a-z0-9_-]*)+(?:" + IdSegment + @"|\?[a-z][a-z0-9_-]*=|#[a-z]{4,}(?=[)_-]))";

    private const string LinkAddress = @"\((?:(?i:[a-z][a-z0-9+.-]*://|www\.)|(?:mailto|tel):|\.{1,2}/|" + AppPath + @"|#(?![0-9a-f]{3,8}\))[a-z]{4,}(?=[)_-])|\?[a-z][a-z0-9_-]*=|"
        + AddressRest + @"\.(?i:png|jpe?g|gif|webp|svg|pdf|html?|md)(?=[)?#]))" + AddressRest + @"\)";

    /// <param name="text">The raw markdown text of the answer</param>
    public static string Sanitize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        var result = CodeFenceRegex().Replace(text, string.Empty);
        result = ImageRegex().Replace(result, "$1");
        result = LinkRegex().Replace(result, "$1");
        result = InlineCodeRegex().Replace(result, "$1");
        result = BoldRegex().Replace(result, "$2");
        result = ItalicRegex().Replace(result, "$1");
        result = UnpairedBoldRegex().Replace(result, string.Empty);
        result = DoubleUnderscoreRegex().Replace(result, "$1");
        result = HeadingRegex().Replace(result, string.Empty);
        result = BlockquoteRegex().Replace(result, string.Empty);
        result = HorizontalRuleRegex().Replace(result, string.Empty);
        result = ListBulletRegex().Replace(result, string.Empty);
        result = TableSeparatorRowRegex().Replace(result, string.Empty);
        result = result.Replace('|', ' ');
        result = ExcessNewlinesRegex().Replace(result, "\n\n");

        return result.Trim();
    }

    [GeneratedRegex(@"^\s*```[^\n`]*$", RegexOptions.Multiline)]
    private static partial Regex CodeFenceRegex();

    [GeneratedRegex(@"!\[([^\[\]]*)\]" + LinkAddress)]
    private static partial Regex ImageRegex();

    [GeneratedRegex(@"(?<![\p{L}\p{N}\])])\[([^\[\]]+)\]" + LinkAddress)]
    private static partial Regex LinkRegex();

    [GeneratedRegex("`([^`]*)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(StarBoundary + @"(\*{2,3})(?=[^\s*/\\.,;:!?)])((?:[^*\n]|\*(?!\*))+)(?<=[^\s/\\])\1(?!\*)" + AfterStars)]
    private static partial Regex BoldRegex();

    [GeneratedRegex(StarBoundary + @"(?<![""'])\*(?=[^\s*/\\.,;:!?)\-_])([^*\n]+)(?<=[^\s/\\])\*(?!\*|-\S|[.,:;?][{\[.?])" + AfterStars)]
    private static partial Regex ItalicRegex();

    [GeneratedRegex(StarBoundary + @"\*{2,3}(?=[^\s*/\\.,;:!?)])|(?<=[^\s*/\\,(])(?<!(?:\p{N}|(?<!\p{L})\p{L})(?=\*+\s*(?:\p{N}|\p{L}(?!\p{L}))))\*{2,3}" + AfterStars)]
    private static partial Regex UnpairedBoldRegex();

    [GeneratedRegex(@"(?<![\p{L}\p{N}_])__(.+?)__(?![\p{L}\p{N}_])", RegexOptions.Singleline)]
    private static partial Regex DoubleUnderscoreRegex();

    [GeneratedRegex(@"^\s{0,3}(?:#(?!\s+[\d|])|#{2,6})\s+", RegexOptions.Multiline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\s*>\s?" + LineWithoutNumber, RegexOptions.Multiline)]
    private static partial Regex BlockquoteRegex();

    [GeneratedRegex(@"^\s*([-*_]\s?){3,}\s*$", RegexOptions.Multiline)]
    private static partial Regex HorizontalRuleRegex();

    [GeneratedRegex(@"^\s*[-*](?:[^\S\n]+" + LineWithoutNumber + @"(?!\||[-*](?:\s|$))|[^\S\n]*$)", RegexOptions.Multiline)]
    private static partial Regex ListBulletRegex();

    [GeneratedRegex(@"^\s*\|?[\s:|-]+\|\s*$", RegexOptions.Multiline)]
    private static partial Regex TableSeparatorRowRegex();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExcessNewlinesRegex();
}
