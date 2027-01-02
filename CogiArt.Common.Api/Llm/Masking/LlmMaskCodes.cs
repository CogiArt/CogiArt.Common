// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// The codes of one request, in memory only. Every spelling of a value has a code of its own, numbered per kind by first appearance,
/// so a code reads back exactly what stood there. A name given up front takes its words along: a word of that name alone is the code of
/// the name with a letter for its place, a word several names share is numbered like a name. Its string form prints a count only.
/// </summary>
internal sealed class LlmMaskCodes
{
    private readonly Dictionary<(LlmMaskKind Kind, string Value), string> _codes = [];
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly int[] _counters = new int[Enum.GetValues<LlmMaskKind>().Length];

    /// <param name="kind">What the value is</param>
    /// <param name="value">The value as it stands in the text</param>
    internal string CodeFor(LlmMaskKind kind, string value)
    {
        if (!_codes.TryGetValue((kind, value), out var code))
        {
            code = LlmMaskDefaults.PrefixOf(kind) + (++_counters[(int)kind]).ToString(LlmMaskDefaults.OrdinalFormat, CultureInfo.InvariantCulture);
            Keep(kind, value, code);
        }

        return code;
    }

    /// <param name="words">Every word that is masked on its own, with its name and its place in it</param>
    internal void AddNameWords(IEnumerable<(string Name, string Word, int Place)> words)
    {
        foreach (var uses in words.GroupBy(use => use.Word, StringComparer.Ordinal).Where(uses => !_codes.ContainsKey((LlmMaskKind.Name, uses.Key))))
        {
            var (name, word, place) = uses.First();
            if (uses.All(use => use.Name == name))
            {
                Keep(LlmMaskKind.Name, word, CodeFor(LlmMaskKind.Name, name) + (char)(LlmMaskDefaults.FirstWordLetter + place));
            }
            else
            {
                CodeFor(LlmMaskKind.Name, word);
            }
        }
    }

    internal bool TryRead(string code, out string value) => _values.TryGetValue(code, out value!);

    public override string ToString() => $"{nameof(LlmMaskCodes)} ({_values.Count})";

    private void Keep(LlmMaskKind kind, string value, string code)
    {
        _codes[(kind, value)] = code;
        _values[code] = value;
    }
}
