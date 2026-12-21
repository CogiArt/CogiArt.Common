// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Common.Api.Core.Tokens;

/// <summary>
/// Generates, hashes and shape-checks the bearer tokens of the library's areas (MCP tokens, device tokens): the app's prefix and
/// <see cref="RandomBytes"/> random bytes in Base64url without padding (43 characters). Only the lower-case hex SHA-256 is ever stored;
/// a token has 256 random bits, so nothing can be guessed from its hash.
/// </summary>
public static class KcTokenGenerator
{
    public const int RandomBytes = 32;
    public const int DisplaySuffixLength = 4;
    private const string Base64UrlCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
    private static readonly SearchValues<char> Base64UrlAlphabet = SearchValues.Create(Base64UrlCharacters);
    private static readonly int RandomPartLength = Base64Url.GetEncodedLength(RandomBytes);

    /// <param name="prefix">The app's token prefix</param>
    public static KcGeneratedToken Generate(string prefix)
    {
        var plainKey = prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));
        return new KcGeneratedToken(plainKey, Hash(plainKey), plainKey[^DisplaySuffixLength..]);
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
