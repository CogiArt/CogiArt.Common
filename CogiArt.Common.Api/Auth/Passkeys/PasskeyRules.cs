// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// The rules of the passkeys that need no library. The signature counter of an answer must grow, except for an authenticator that never
/// counts (stored and presented both 0, as synced passkeys do). A name is trimmed, not empty, at most
/// <see cref="PasskeyDefaults.NameMaxLength"/> characters and free of control characters. An origin is exactly what the browser names:
/// https with a DNS name, or http with <c>localhost</c>; no path, no address.
/// </summary>
public static class PasskeyRules
{
    private const string LocalHost = "localhost";

    /// <param name="stored">The counter of the last accepted use</param>
    /// <param name="presented">The counter the authenticator signed now</param>
    public static bool IsSignCountAcceptable(long stored, long presented) =>
        (stored == 0 && presented == 0) || presented > stored;

    /// <param name="name">The name the owner typed</param>
    /// <returns>The name to store, or null when it breaks a rule</returns>
    public static string? NormalizeName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > PasskeyDefaults.NameMaxLength || trimmed.Any(char.IsControl) ? null : trimmed;
    }

    /// <param name="origin">The address of the app's own page</param>
    /// <param name="needsHttps">True in the server mode</param>
    public static bool IsOriginValid(string origin, bool needsHttps) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.Ordinal)
        && uri.HostNameType == UriHostNameType.Dns
        && string.Equals(uri.IdnHost, uri.Host, StringComparison.Ordinal)
        && (uri.Scheme == Uri.UriSchemeHttps || (!needsHttps && uri.Scheme == Uri.UriSchemeHttp && uri.Host == LocalHost));
}
