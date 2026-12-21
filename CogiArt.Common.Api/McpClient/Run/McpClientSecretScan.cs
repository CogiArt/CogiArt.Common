// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// Finds the owner's stored tokens in tool arguments and removes them from results. The scan reads every leaf (keys, strings and the raw
/// text of numbers), each on its own, all joined in document order and the values alone joined; it decodes percent-encoding, and base64 (standard or URL-safe, at
/// each of the four offsets) and hex runs of at most <see cref="MaxDecodedRunChars"/> characters; every candidate is folded (control,
/// format and white-space characters removed, lower case) and compared with the folded token; the base64 forms of the token at each
/// alignment are also looked for directly. The redaction walks a result and replaces the token, its other-case, percent-, hex- and
/// base64 forms in every key and string with <see cref="Redacted"/>, and a number whose text holds a token with that text.
/// </summary>
internal static partial class McpClientSecretScan
{
    public const string Redacted = "[redacted]";
    internal const int MaxDecodedRunChars = 8192;
    private const int MinEncodedRunChars = 16;
    private const int Base64Group = 4;
    private const int Base64Bytes = 3;
    private const int PercentDecodeRounds = 2;
    private const int HexDigitsPerByte = 2;

    /// <param name="values">The arguments</param>
    /// <param name="tokens">The owner's stored tokens in clear text</param>
    public static bool Carries(JsonObject values, IReadOnlyList<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return false;
        }

        var leaves = new List<string>();
        var valueLeaves = new List<string>();
        Collect(values, leaves, valueLeaves);
        var candidates = new List<string>();
        foreach (var text in leaves.Append(string.Concat(leaves)).Append(string.Concat(valueLeaves)))
        {
            Expand(text, candidates);
        }

        var folded = candidates.Select(Fold).ToList();
        var stripped = candidates.Select(Strip).ToList();
        foreach (var token in tokens.Where(token => token.Length > 0))
        {
            var foldedToken = Fold(token);
            if (foldedToken.Length > 0 && folded.Any(text => text.Contains(foldedToken, StringComparison.Ordinal)))
            {
                return true;
            }

            var cores = Base64Cores(token);
            if (stripped.Any(text => cores.Any(core => text.Contains(core, StringComparison.Ordinal))))
            {
                return true;
            }
        }

        return false;
    }

    /// <param name="frame">A result frame</param>
    /// <param name="tokens">The owner's stored tokens in clear text</param>
    public static JsonObject Redact(JsonObject frame, IReadOnlyList<string> tokens)
    {
        var forms = tokens.Where(token => token.Length > 0).SelectMany(Forms).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(form => form.Length).ToList();
        return forms.Count == 0 ? frame : (JsonObject)RedactNode(frame, forms)!;
    }

    private static JsonNode? RedactNode(JsonNode? node, IReadOnlyList<string> forms)
    {
        switch (node)
        {
            case JsonObject value:
                var copy = new JsonObject();
                foreach (var pair in value)
                {
                    copy[Replace(pair.Key, forms)] = RedactNode(pair.Value, forms);
                }

                return copy;
            case JsonArray items:
                var list = new JsonArray();
                foreach (var item in items)
                {
                    list.Add(RedactNode(item, forms));
                }

                return list;
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.String:
                return JsonValue.Create(Replace(leaf.GetValue<string>(), forms));
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.Number:
                var text = leaf.ToJsonString();
                var replaced = Replace(text, forms);
                return replaced == text ? leaf.DeepClone() : JsonValue.Create(replaced);
            default:
                return node?.DeepClone();
        }
    }

    private static string Replace(string text, IReadOnlyList<string> forms)
    {
        foreach (var form in forms)
        {
            text = text.Replace(form, Redacted, StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }

    private static IEnumerable<string> Forms(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);
        yield return token;
        yield return Uri.EscapeDataString(token);
        yield return Convert.ToHexString(bytes);
        foreach (var core in Base64Cores(token))
        {
            yield return core;
        }
    }

    private static List<string> Base64Cores(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);
        var cores = new List<string>();
        for (var offset = 0; offset < Base64Bytes; offset++)
        {
            var encoded = Convert.ToBase64String([.. new byte[offset], .. bytes]);
            var skip = offset == 0 ? 0 : offset + 1;
            var keep = (bytes.Length - (Base64Bytes - offset) % Base64Bytes) / Base64Bytes * Base64Group;
            if (keep >= MinEncodedRunChars && skip + keep <= encoded.Length)
            {
                var core = encoded.Substring(skip, keep);
                cores.Add(core);
                cores.Add(core.Replace('+', '-').Replace('/', '_'));
            }
        }

        return cores;
    }

    private static void Expand(string text, List<string> candidates)
    {
        var current = text;
        candidates.Add(current);
        for (var round = 0; round < PercentDecodeRounds && current.Contains('%', StringComparison.Ordinal); round++)
        {
            current = PercentDecode(current);
            candidates.Add(current);
        }

        var stripped = Strip(current);
        foreach (Match run in Base64Run().Matches(stripped))
        {
            foreach (var decoded in DecodeBase64(run.Value))
            {
                candidates.Add(decoded);
            }
        }

        foreach (Match run in HexRun().Matches(stripped))
        {
            candidates.Add(DecodeHex(run.Value));
            candidates.Add(DecodeHex(run.Value[1..]));
        }
    }

    private static string PercentDecode(string text)
    {
        try
        {
            return Uri.UnescapeDataString(text);
        }
        catch (UriFormatException)
        {
            return text;
        }
    }

    private static IEnumerable<string> DecodeBase64(string run)
    {
        var normalized = run.TrimEnd('=').Replace('-', '+').Replace('_', '/');
        for (var offset = 0; offset < Base64Group && normalized.Length - offset >= MinEncodedRunChars; offset++)
        {
            var part = normalized[offset..];
            part = part[..(part.Length - part.Length % Base64Group)];
            var buffer = new byte[part.Length / Base64Group * Base64Bytes];
            if (Convert.TryFromBase64String(part, buffer, out var written))
            {
                yield return Encoding.UTF8.GetString(buffer, 0, written);
            }
        }
    }

    private static string DecodeHex(string run)
    {
        var even = run[..(run.Length - run.Length % HexDigitsPerByte)];
        try
        {
            return Encoding.UTF8.GetString(Convert.FromHexString(even));
        }
        catch (FormatException)
        {
            return string.Empty;
        }
    }

    private static void Collect(JsonNode? node, List<string> leaves, List<string> valueLeaves)
    {
        switch (node)
        {
            case JsonObject value:
                foreach (var pair in value)
                {
                    leaves.Add(pair.Key);
                    Collect(pair.Value, leaves, valueLeaves);
                }

                break;
            case JsonArray items:
                foreach (var item in items)
                {
                    Collect(item, leaves, valueLeaves);
                }

                break;
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.String:
                leaves.Add(leaf.GetValue<string>());
                valueLeaves.Add(leaf.GetValue<string>());
                break;
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.Number:
                leaves.Add(leaf.ToJsonString());
                valueLeaves.Add(leaf.ToJsonString());
                break;
        }
    }

    private static string Strip(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (!char.IsWhiteSpace(character) && CharUnicodeInfo.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static string Fold(string text) => Strip(text).ToLowerInvariant();

    [GeneratedRegex(@"[A-Za-z0-9+/_-]{16,8192}={0,2}", RegexOptions.CultureInvariant)]
    private static partial Regex Base64Run();

    [GeneratedRegex(@"[0-9A-Fa-f]{32,8192}", RegexOptions.CultureInvariant)]
    private static partial Regex HexRun();
}
