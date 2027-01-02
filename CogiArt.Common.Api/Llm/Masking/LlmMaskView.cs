// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// A text as the matchers read it: JSON escapes are decoded, also where JSON stands inside JSON, and every kind of space and hyphen is
/// the plain one. It knows where each character stands in the raw text, so a match is cut out there and everything else stays as it is.
/// Nobody can tell whether "\t" in a text is an escape or the start of a folder name, so <see cref="Readings"/> gives both readings; only
/// an escape with four hex digits is always one.
/// </summary>
internal sealed partial class LlmMaskView
{
    private const char Backslash = '\\';
    private const char Space = ' ';
    private const char Hyphen = '-';
    private const char FirstTypographicHyphen = '\u2010';
    private const char LastTypographicHyphen = '\u2013';
    private const char Taken = '\uFFFC';
    private const string HexGroup = "hex";
    private const string SignGroup = "sign";

    private readonly string _raw;
    private readonly List<int>? _starts;

    /// <param name="raw">The text as it is sent or received</param>
    internal LlmMaskView(string raw)
        : this(raw, Levels(raw)[^1])
    {
    }

    private LlmMaskView(string raw, (string Text, List<int>? Starts) level)
    {
        _raw = raw;
        _starts = level.Starts;
        var text = level.Text;
        Text = string.Create(text.Length, text, static (target, source) =>
        {
            for (var i = 0; i < target.Length; i++)
            {
                target[i] = Plain(source[i]);
            }
        });
    }

    internal string Text { get; }

    /// <summary>Every reading of a text, from the one with all escapes decoded to the one with none; only one when there is no escape.</summary>
    internal static IReadOnlyList<LlmMaskView> Readings(string raw)
    {
        var levels = Levels(raw);
        var readings = new List<LlmMaskView> { new(raw, levels[^1]) };
        foreach (var (text, starts) in levels.SkipLast(1).Reverse())
        {
            readings.Add(new LlmMaskView(raw, (Escape().Replace(text, escape => escape.Groups[HexGroup].Success ? new string(Taken, escape.Length) : escape.Value), starts)));
        }

        return readings;
    }

    /// <param name="index">A position in <see cref="Text"/>, or its length</param>
    internal int RawIndex(int index) => _starts is null ? index : _starts[index];

    /// <summary>The value of a match as it stood in the raw text, on one line; where it was written with escapes, the decoded value.</summary>
    internal string ValueOf(int index, int length)
    {
        var value = _raw[RawIndex(index)..RawIndex(index + length)];
        return string.Concat((value.Contains(Backslash) ? Text.Substring(index, length) : value).Select(character => char.IsControl(character) ? Space : character));
    }

    private static List<(string Text, List<int>? Starts)> Levels(string raw)
    {
        var levels = new List<(string Text, List<int>? Starts)> { (raw, null) };
        while (levels.Count <= LlmMaskDefaults.MaxEscapeDepth && levels[^1].Text.Contains(Backslash) && Escape().Matches(levels[^1].Text) is { Count: > 0 } escapes)
        {
            levels.Add(Decoded(levels[^1].Text, escapes, levels[^1].Starts));
        }

        return levels;
    }

    private static (string Text, List<int>? Starts) Decoded(string text, MatchCollection escapes, List<int>? starts)
    {
        var builder = new StringBuilder(text.Length);
        var positions = new List<int>(text.Length + 1);
        var position = 0;
        foreach (Match escape in escapes)
        {
            Copy(escape.Index);
            builder.Append(Value(escape));
            positions.Add(Raw(escape.Index));
            position = escape.Index + escape.Length;
        }

        Copy(text.Length);
        positions.Add(Raw(text.Length));
        return (builder.ToString(), positions);

        int Raw(int index) => starts is null ? index : starts[index];

        void Copy(int end)
        {
            for (; position < end; position++)
            {
                builder.Append(text[position]);
                positions.Add(Raw(position));
            }
        }
    }

    private static char Value(Match escape) =>
        escape.Groups[HexGroup] is { Success: true } hex
            ? (char)ushort.Parse(hex.ValueSpan, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
            : escape.Groups[SignGroup].Value[0] switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                'b' => '\b',
                'f' => '\f',
                var sign => sign,
            };

    private static char Plain(char character) =>
        char.GetUnicodeCategory(character) == UnicodeCategory.SpaceSeparator ? Space
        : character is >= FirstTypographicHyphen and <= LastTypographicHyphen ? Hyphen
        : character;

    [GeneratedRegex("""\\(?:u(?<hex>[0-9A-Fa-f]{4})|(?<sign>["\\/bfnrt]))""", RegexOptions.CultureInvariant)]
    private static partial Regex Escape();
}
