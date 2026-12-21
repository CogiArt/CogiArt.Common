// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// Brings a host name into the one form the outbound address guard compares: trimmed, without the trailing dot of a fully qualified
/// name (<c>localhost.</c>), in its ASCII (punycode) form (<c>müller.lan</c> and <c>xn--mller-kva.lan</c> are the same name) and in
/// lower case.
/// </summary>
public static class KcHostNames
{
    private const char TrailingDot = '.';

    /// <param name="host">A host name from an allow-list entry or a request</param>
    /// <returns>The compared form; null when the name is empty or not a valid internationalised name</returns>
    public static string? Normalize(string? host)
    {
        var trimmed = host?.Trim().TrimEnd(TrailingDot);
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        try
        {
            return new IdnMapping().GetAscii(trimmed).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
