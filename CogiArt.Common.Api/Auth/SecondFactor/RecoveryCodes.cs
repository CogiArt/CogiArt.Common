// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Makes and reads the recovery codes: new codes drawn uniformly from <see cref="RecoveryCodeDefaults.Alphabet"/> by the system's
/// cryptographic random source, shown in two groups. <see cref="Normalize"/> is the one rule for a typed code; only the normalized form is
/// ever hashed or compared.
/// </summary>
public static class RecoveryCodes
{
    /// <summary>New codes in their display form (<c>XXXXX-XXXXX</c>), all different.</summary>
    public static IReadOnlyList<string> Generate()
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        while (codes.Count < RecoveryCodeDefaults.Count)
        {
            codes.Add(RandomNumberGenerator.GetString(RecoveryCodeDefaults.Alphabet, RecoveryCodeDefaults.Length));
        }

        return [.. codes.Select(Display)];
    }

    /// <param name="typed">The code as typed</param>
    /// <returns>The code in upper case without spaces and separators, or null when it is not a code</returns>
    public static string? Normalize(string? typed)
    {
        if (typed is null || typed.Length > RecoveryCodeDefaults.InputLength)
        {
            return null;
        }

        var code = string.Concat(typed
            .Where(character => !char.IsWhiteSpace(character) && character != RecoveryCodeDefaults.GroupSeparator)
            .Select(char.ToUpperInvariant));
        return code.Length == RecoveryCodeDefaults.Length && code.All(RecoveryCodeDefaults.Alphabet.Contains) ? code : null;
    }

    private static string Display(string code) =>
        $"{code[..RecoveryCodeDefaults.GroupLength]}{RecoveryCodeDefaults.GroupSeparator}{code[RecoveryCodeDefaults.GroupLength..]}";
}