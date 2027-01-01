// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The masking of one request and the way back. Forward it replaces, in this order, values of a fixed shape, text that already looks
/// like a code, the given values and the given names; matches never overlap. Back it accepts a code also with another separator or in
/// other letter case, unless it is the end of a longer word, and a code in its exact form that nobody gave out becomes <see cref="LlmMaskDefaults.Withheld"/>. No value holds a quote, a backslash or a
/// control character, so putting it back never breaks JSON. Its string form prints a count only. Not thread-safe.
/// </summary>
internal sealed partial class LlmMask
{
    private const string NumberGroup = "number";
    private const string PlaceGroup = "place";
    private const string KindGroup = "kind";
    private const string AnySpace = @"\s+";

    private readonly LlmMaskCodes _codes = new();
    private readonly LlmMaskNames _names;
    private readonly List<(LlmMaskKind Kind, Regex Pattern)> _literals = [];

    /// <param name="values">The app's own values, which take the first numbers</param>
    internal LlmMask(IReadOnlyList<LlmMaskValue> values)
    {
        var names = new List<string>();
        foreach (var value in values.Select(given => given with { Value = Clean(given.Value) }))
        {
            var isPhrase = value.Kind == LlmMaskKind.Name && LlmMaskNames.IsPhrase(value.Value);
            if (!isPhrase && value.Value.Length < LlmMaskDefaults.MinimumLiteralChars)
            {
                continue;
            }

            if (!isPhrase)
            {
                _literals.Add((value.Kind, Literal(value.Value)));
            }

            if (value.Kind == LlmMaskKind.Name)
            {
                names.Add(value.Value);
            }

            _codes.CodeFor(value.Kind, value.Value);
        }

        _names = new LlmMaskNames(names);
        _codes.AddNameWords(LlmMaskNames.WordsOf(names));
    }

    /// <summary>True once a text got a code.</summary>
    internal bool WroteCodes { get; private set; }

    internal string Mask(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var view = new LlmMaskView(text);
        var covered = new bool[view.Text.Length];
        var found = new List<LlmMaskMatch>();
        Take(LlmMaskPatterns.Find(view.Text));
        Take(CodeLike().Matches(view.Text).Select(match => new LlmMaskMatch(LlmMaskKind.Reference, match.Index, match.Length)));
        Take(_literals.SelectMany(literal => literal.Pattern.Matches(view.Text).Select(match => new LlmMaskMatch(literal.Kind, match.Index, match.Length))));
        Take(_names.Find(view.Text, covered));
        WroteCodes |= found.Count > 0;
        return Replaced(text, view, found.OrderBy(match => match.Index), match => _codes.CodeFor(match.Kind, view.ValueOf(match.Index, match.Length)));

        void Take(IEnumerable<LlmMaskMatch> matches)
        {
            foreach (var match in matches)
            {
                var place = covered.AsSpan(match.Index, match.Length);
                if (!place.Contains(true))
                {
                    place.Fill(true);
                    found.Add(match);
                }
            }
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
        var missed = 0;
        var restored = Replaced(
            text,
            view,
            CodeLike().Matches(view.Text).Select(match => (Match: match, Value: Read(view.Text, match))).Where(code => code.Value is not null || IsExact(code.Match)),
            code => code.Match.Index,
            code => code.Match.Length,
            code =>
            {
                missed += code.Value is null ? 1 : 0;
                return code.Value ?? LlmMaskDefaults.Withheld;
            });
        unknown = missed;
        return restored;
    }

    public override string ToString() => $"{nameof(LlmMask)} ({_codes})";

    private string? Read(string text, Match match)
    {
        if (!IsExact(match) && match.Index > 0 && char.IsLetterOrDigit(text[match.Index - 1]))
        {
            return null;
        }

        var place = match.Groups[PlaceGroup].Value;
        var code = Code(match);
        return place.Length > 0 && _codes.TryRead(code + place, out var word) ? word
            : _codes.TryRead(code, out var value) ? value + place
            : null;
    }

    private static bool IsExact(Match match) => match.Value.StartsWith(Code(match), StringComparison.Ordinal);

    private static string Code(Match match) =>
        LlmMaskDefaults.CodeMark + match.Groups[KindGroup].Value.ToUpperInvariant() + LlmMaskDefaults.CodeSeparator + match.Groups[NumberGroup].Value;

    private static string Replaced(string text, LlmMaskView view, IEnumerable<LlmMaskMatch> matches, Func<LlmMaskMatch, string> replacement) =>
        Replaced(text, view, matches, match => match.Index, match => match.Length, replacement);

    private static string Replaced<T>(
        string text, LlmMaskView view, IEnumerable<T> matches, Func<T, int> index, Func<T, int> length, Func<T, string> replacement)
    {
        var builder = new StringBuilder(text.Length);
        var position = 0;
        foreach (var match in matches)
        {
            builder.Append(text, position, view.RawIndex(index(match)) - position).Append(replacement(match));
            position = view.RawIndex(index(match) + length(match));
        }

        return builder.Append(text, position, text.Length - position).ToString();
    }

    private static string Clean(string value)
    {
        var plain = new string(value.Select(character => char.IsControl(character) || character is '"' or '\\' ? ' ' : character).ToArray());
        return string.Join(' ', plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static Regex Literal(string value) =>
        new(
            @"(?<![\p{L}\p{N}])" + string.Join(AnySpace, new LlmMaskView(value).Text.Split(' ').Select(Regex.Escape)) + @"(?![\p{L}\p{N}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(
        "X(?<kind>" + LlmMaskDefaults.KindAlternation + ")[-_ ]?(?<number>[0-9]{4,})(?<place>(?-i:[A-W]))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CodeLike();
}
