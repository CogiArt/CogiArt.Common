// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Klacks.Common.Api.Mcp.Tokens;

/// <summary>
/// Generates, hashes and shape-checks MCP tokens: the app's prefix and 32 random bytes in Base64url without padding (43 characters).
/// </summary>
public static class McpTokenGenerator
{
    public const int RandomBytes = 32;
    private const string Base64UrlCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
    private static readonly SearchValues<char> Base64UrlAlphabet = SearchValues.Create(Base64UrlCharacters);
    private static readonly int RandomPartLength = Base64Url.GetEncodedLength(RandomBytes);

    /// <param name="prefix">The app's token prefix</param>
    public static McpGeneratedToken Generate(string prefix)
    {
        var plainKey = prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));
        return new McpGeneratedToken(plainKey, Hash(plainKey), plainKey[^McpFieldLimits.DisplaySuffixLength..]);
    }

    /// <param name="plainKey">A token string</param>
    public static string Hash(string plainKey) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plainKey)));

    /// <param name="candidate">A string that claims to be a token</param>
    /// <param name="prefix">The app's token prefix</param>
    public static bool IsWellFormed(string candidate, string prefix) =>
        candidate.Length == prefix.Length + RandomPartLength
        && candidate.StartsWith(prefix, StringComparison.Ordinal)
        && !candidate.AsSpan(prefix.Length).ContainsAnyExcept(Base64UrlAlphabet);
}
