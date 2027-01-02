// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The masking of one request and the way back. Forward it replaces, in this order, values of a fixed shape, text that already looks
/// like a code, the given values, the longest first, and the given names, each in every reading of the text (<see cref="LlmMaskView"/>).
/// Matches never overlap; what an earlier one leaves of a given value or name is replaced by itself. Back it accepts a code also with
/// another separator or in other letter case, unless it is the end of a longer word. A capital behind the code of a name that stands for none of its words makes the code unknown,
/// but for the S of a genitive; a word written onto a code stays whole.
/// The code of a name without its letter stands for the whole name when a word of that name was given out. Only a code this mask wrote into a text is given
/// out: what it stands for, or a word of it, was in the request, so an answer can bring back nothing else. A code that nobody gave out becomes
/// <see cref="LlmMaskDefaults.Withheld"/>, also one in another form or cut short; a word that only resembles one stays. No value holds a quote, a backslash or a
/// control character, so putting it back never breaks JSON. Its string form prints a count only. Not thread-safe.
/// </summary>
internal sealed partial class LlmMask
{
    private const string NumberGroup = "number";
    private const string PlaceGroup = "place";
    private const string KindGroup = "kind";
    private const string AnySpace = @"\s+";
    private const string WordStart = @"(?<![\p{L}\p{N}])";
    private const char Zero = '0';

    private readonly LlmMaskCodes _codes = new();
    private readonly HashSet<string> _given = new(StringComparer.Ordinal);
    private readonly LlmMaskNames _names;
    private readonly IReadOnlyList<(LlmMaskKind Kind, Regex Pattern)> _literals;

    /// <param name="values">The app's own values, which take the first numbers</param>
    internal LlmMask(IReadOnlyList<LlmMaskValue> values)
    {
        var names = new List<string>();
        var literals = new List<LlmMaskValue>();
        foreach (var value in values.Select(given => given with { Value = Clean(given.Value) }))
        {
            var isName = value is { Kind: LlmMaskKind.Name, WholeOnly: false };
            var isPhrase = isName && LlmMaskNames.IsPhrase(value.Value);
            if (!isPhrase && value.Value.Length < LlmMaskDefaults.MinimumLiteralChars)
            {
                continue;
            }

            if (!isPhrase)
            {
                literals.Add(value);
            }

            if (isName)
            {
                names.Add(value.Value);
            }

            _codes.CodeFor(value.Kind, value.Value);
        }

        _literals = literals.OrderByDescending(value => value.Value.Length).Select(value => (value.Kind, Literal(value))).ToList();
        _names = new LlmMaskNames(names);
        _codes.AddNameWords(LlmMaskNames.WordsOf(names));
    }

    /// <summary>How many places got a code so far.</summary>
    internal int Replacements { get; private set; }

    internal string Mask(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var readings = LlmMaskView.Readings(text);
        var covered = new bool[text.Length];
        var found = new List<(int Start, int End, LlmMaskKind Kind, string Value)>();
        Take(view => LlmMaskPatterns.Find(view.Text), false);
        Take(view => CodeLike().Matches(view.Text).Select(match => new LlmMaskMatch(LlmMaskKind.Reference, match.Index, match.Length)), false);
        foreach (var (kind, pattern) in _literals)
        {
            Take(view => pattern.Matches(view.Text).Select(match => new LlmMaskMatch(kind, match.Index, match.Length)), true);
        }

        Take(view => _names.Find(view.Text), true);
        Replacements += found.Count;
        return Replaced(text, found.OrderBy(match => match.Start), match => (match.Start, match.End), match => Given(_codes.CodeFor(match.Kind, match.Value)));

        void Take(Func<LlmMaskView, IEnumerable<LlmMaskMatch>> find, bool takesRest)
        {
            foreach (var view in readings)
            {
                foreach (var match in find(view))
                {
                    var (start, end) = (view.RawIndex(match.Index), view.RawIndex(match.Index + match.Length));
                    if (!covered.AsSpan(start, end - start).Contains(true))
                    {
                        Add(view, match);
                    }
                    else if (takesRest)
                    {
                        Rests(view, match, covered).ForEach(rest => Add(view, rest));
                    }
                }
            }
        }

        string Given(string code)
        {
            _given.Add(code);
            return code;
        }

        void Add(LlmMaskView view, LlmMaskMatch match)
        {
            var (start, end) = (view.RawIndex(match.Index), view.RawIndex(match.Index + match.Length));
            covered.AsSpan(start, end - start).Fill(true);
            found.Add((start, end, match.Kind, view.ValueOf(match.Index, match.Length)));
        }
    }

    internal string Restore(string? text) => Restore(text, out _);

    /// <param name="text">What the model wrote</param>
    /// <param name="unknown">How many codes nobody gave out</param>
    internal string Restore(string? text, out int unknown)
    {
        unknown = 0;
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var view = new LlmMaskView(text);
        var codes = CodeLike().Matches(view.Text).Select(match => (Match: match, Value: Read(view.Text, match))).ToList();
        codes.RemoveAll(code => code.Value is null && !IsExact(code.Match) && !IsOtherForm(view.Text, code.Match));
        unknown = codes.Count(code => code.Value is null);
        return Replaced(
            text,
            codes,
            code => (view.RawIndex(code.Match.Index), view.RawIndex(code.Match.Index + code.Match.Length)),
            code => code.Value ?? LlmMaskDefaults.Withheld + (StandsAlone(view.Text, code.Match) ? string.Empty : code.Match.Groups[PlaceGroup].Value));
    }

    public override string ToString() => $"{nameof(LlmMask)} ({_codes})";

    private string? Read(string text, Match match)
    {
        if (!IsExact(match) && IsInsideWord(text, match))
        {
            return null;
        }

        var place = match.Groups[PlaceGroup].Value;
        var code = Code(match);
        var given = _given.Contains(code);
        return place.Length > 0 && StandsAlone(text, match) && (given || _given.Contains(code + place)) && _codes.TryRead(code + place, out var word) ? word
            : given && !IsInventedWord(text, match) && _codes.TryRead(code, out var value) ? value + place
            : place.Length == 0 && !IsLetterAt(text, match.Index + match.Length) && IsWordGiven(code) && _codes.TryRead(code, out var whole) ? whole
            : null;
    }

    /// <summary>A word of this name went out under the same number, so the code without a letter can mean no other name.</summary>
    private bool IsWordGiven(string code) => _given.Any(other => other.Length == code.Length + 1 && other.StartsWith(code, StringComparison.Ordinal) && char.IsLetter(other[^1]));

    private bool IsOtherForm(string text, Match match)
    {
        var number = match.Groups[NumberGroup].Value;
        return !IsInsideWord(text, match) && (number[0] == Zero || match.Value.StartsWith(Prefix(match), StringComparison.Ordinal) || _codes.TryRead(Prefix(match) + number.PadLeft(LlmMaskDefaults.CodeDigits, Zero), out _));
    }

    /// <summary>The letter for a word, with or without a genitive s behind it, and not the first one of a word written onto the code.</summary>
    private static bool StandsAlone(string text, Match match)
    {
        var end = match.Index + match.Length;
        return !IsLetterAt(text, end) || (char.ToUpperInvariant(text[end]) == LlmMaskDefaults.GenitiveCapital && !IsLetterAt(text, end + 1));
    }

    private static bool IsLetterAt(string text, int index) => index < text.Length && char.IsLetter(text[index]);

    private static bool IsInventedWord(string text, Match match)
    {
        var (place, end) = (match.Groups[PlaceGroup].Value, match.Index + match.Length);
        return place.Length > 0 && place[0] != LlmMaskDefaults.GenitiveCapital && Prefix(match) == LlmMaskDefaults.PrefixOf(LlmMaskKind.Name)
            && !IsLetterAt(text, end);
    }

    private static bool IsInsideWord(string text, Match match) => match.Index > 0 && char.IsLetterOrDigit(text[match.Index - 1]);

    private static bool IsExact(Match match) =>
        match.Groups[NumberGroup].Length >= LlmMaskDefaults.CodeDigits && match.Value.StartsWith(Code(match), StringComparison.Ordinal);

    private static string Code(Match match) => Prefix(match) + match.Groups[NumberGroup].Value;

    private static string Prefix(Match match) => LlmMaskDefaults.CodeMark + match.Groups[KindGroup].Value.ToUpperInvariant() + LlmMaskDefaults.CodeSeparator;

    private static List<LlmMaskMatch> Rests(LlmMaskView view, LlmMaskMatch match, bool[] covered)
    {
        var rests = new List<LlmMaskMatch>();
        var end = match.Index + match.Length;
        for (var start = match.Index; start < end; start++)
        {
            var stop = start;
            while (stop < end && !covered.AsSpan(view.RawIndex(stop), view.RawIndex(stop + 1) - view.RawIndex(stop)).Contains(true))
            {
                stop++;
            }

            var (first, last) = (start, stop - 1);
            while (first < last && !char.IsLetterOrDigit(view.Text[first]))
            {
                first++;
            }

            while (last > first && !char.IsLetterOrDigit(view.Text[last]))
            {
                last--;
            }

            if (last - first + 1 >= LlmMaskDefaults.MinimumRestChars)
            {
                rests.Add(new LlmMaskMatch(match.Kind, first, last - first + 1));
            }

            start = stop;
        }

        return rests;
    }

    private static string Replaced<T>(string text, IEnumerable<T> matches, Func<T, (int Start, int End)> range, Func<T, string> replacement)
    {
        var builder = new StringBuilder(text.Length);
        var position = 0;
        foreach (var match in matches)
        {
            var (start, end) = range(match);
            builder.Append(text, position, start - position).Append(replacement(match));
            position = end;
        }

        return builder.Append(text, position, text.Length - position).ToString();
    }

    private static string Clean(string value)
    {
        var plain = new string(value.Select(character => char.IsControl(character) || character is '"' or '\\' ? ' ' : character).ToArray());
        return string.Join(' ', plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool CanBeYear(string figures) =>
        int.TryParse(figures, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= LlmMaskDefaults.EarliestYear and <= LlmMaskDefaults.LatestYear;

    private static Regex Literal(LlmMaskValue value)
    {
        var isPostalCode = value.Kind == LlmMaskKind.Address && value.Value.All(char.IsAsciiDigit);
        return new(
            (isPostalCode ? LlmMaskDefaults.NoAmountBefore : string.Empty)
            + (isPostalCode && CanBeYear(value.Value) ? LlmMaskDefaults.NoYearBefore : string.Empty)
            + @"(?<![\p{L}\p{N}])" + (isPostalCode ? LlmMaskNumberWords.Pattern(value.Value) : string.Join(AnySpace, new LlmMaskView(value.Value).Text.Split(' ').Select(word => SharpS().Replace(Regex.Escape(word), "(?:ss|ß)")))) + @"(?![\p{L}\p{N}])"
            + (isPostalCode ? LlmMaskDefaults.NoAmountBehind : string.Empty),
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    [GeneratedRegex("ss|ß", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharpS();

    [GeneratedRegex(
        "X(?<kind>" + LlmMaskDefaults.KindAlternation + ")(?:[-_ ]?(?<number>[0-9]{4,})|(?<=" + WordStart + "X(?:" + LlmMaskDefaults.KindAlternation
        + "))[-_ ](?<number>[0-9]{1,3})(?![0-9]))(?<place>(?-i:[A-W]))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CodeLike();
}
