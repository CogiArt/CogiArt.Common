// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// Makes and hashes the one-time pairing code (the reference app's vault pairing code): <see cref="Length"/> characters drawn uniformly
/// from <see cref="Alphabet"/> (Crockford Base32 without I, L, O, U; about 40 bits) by the system generator, shown in two groups. A code
/// has few bits, so a plain hash of it could be tried through by anyone who reads it: only its HMAC-SHA256 under <see cref="ProcessKey"/>
/// is kept, a key drawn when the process starts, never stored or shown; a restart ends every waiting code. A typed code is normalised
/// (letter case, spaces and the separator do not matter) and refused when it cannot be a code, before it is hashed.
/// </summary>
public static class PairingCodeGenerator
{
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int Length = 8;
    public const int GroupLength = 4;
    public const int MaxInputLength = 32;
    public const char Separator = '-';
    private static readonly SearchValues<char> CodeAlphabet = SearchValues.Create(Alphabet);
    private static readonly byte[] ProcessKey = RandomNumberGenerator.GetBytes(HMACSHA256.HashSizeInBytes);

    public static string NewCode() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <param name="code">A code of <see cref="Length"/> characters</param>
    public static string Format(string code) => code[..GroupLength] + Separator + code[GroupLength..];

    /// <param name="typed">What the owner or the client typed or sent</param>
    /// <returns>The code in upper case without separator and spaces, or null when it cannot be a code</returns>
    public static string? Normalize(string? typed)
    {
        if (typed is null || typed.Length > MaxInputLength)
        {
            return null;
        }

        var compact = new string(typed
            .Where(character => character != Separator && !char.IsWhiteSpace(character))
            .Select(char.ToUpperInvariant)
            .ToArray());
        return compact.Length == Length && !compact.AsSpan().ContainsAnyExcept(CodeAlphabet) ? compact : null;
    }

    /// <param name="code">A normalised code</param>
    public static string Hash(string code) => Convert.ToHexStringLower(HMACSHA256.HashData(ProcessKey, Encoding.UTF8.GetBytes(code)));
}
