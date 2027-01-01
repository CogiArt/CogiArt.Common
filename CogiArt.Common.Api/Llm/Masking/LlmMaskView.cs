// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// A text as the matchers read it: JSON escapes are decoded, also where JSON stands inside JSON, and every kind of space and hyphen is
/// the plain one. It knows where each character stands in the raw text, so a match is cut out there and everything else stays as it is.
/// </summary>
internal sealed partial class LlmMaskView
{
    private const char Backslash = '\\';
    private const char Space = ' ';
    private const char Hyphen = '-';
    private const char FirstTypographicHyphen = '\u2010';
    private const char LastTypographicHyphen = '\u2013';
    private const string HexGroup = "hex";
    private const string SignGroup = "sign";

    private readonly string _raw;
    private readonly List<int>? _starts;

    /// <param name="raw">The text as it is sent or received</param>
    internal LlmMaskView(string raw)
    {
        _raw = raw;
        var text = raw;
        for (var depth = 0; depth < LlmMaskDefaults.MaxEscapeDepth && text.Contains(Backslash); depth++)
        {
            var escapes = Escape().Matches(text);
            if (escapes.Count == 0)
            {
                break;
            }

            (text, _starts) = Decoded(text, escapes, _starts);
        }

        Text = string.Create(text.Length, text, static (target, source) =>
        {
            for (var i = 0; i < target.Length; i++)
            {
                target[i] = Plain(source[i]);
            }
        });
    }

    internal string Text { get; }

    /// <param name="index">A position in <see cref="Text"/>, or its length</param>
    internal int RawIndex(int index) => _starts is null ? index : _starts[index];

    /// <summary>The value of a match as it stood in the raw text, on one line; where it was written with escapes, the decoded value.</summary>
    internal string ValueOf(int index, int length)
    {
        var value = _raw[RawIndex(index)..RawIndex(index + length)];
        return string.Concat((value.Contains(Backslash) ? Text.Substring(index, length) : value).Select(character => char.IsControl(character) ? Space : character));
    }

    private static (string Text, List<int> Starts) Decoded(string text, MatchCollection escapes, List<int>? starts)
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
