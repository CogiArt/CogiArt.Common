// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The origin a browser is sent back to after the house: scheme, host and port only, spelled as a browser spells
/// <c>location.origin</c> (lower case, no default port, punycode), https or http to this computer.
/// </summary>
public static class AppLinkReturnOrigin
{
    public const int MaxLength = 500;
    private const string RootPath = "/";
    private static readonly string[] ThisComputer = ["127.0.0.1", "[::1]", "localhost"];

    /// <returns>The stored spelling; null when the value is not such an origin</returns>
    public static string? Normalize(string? origin)
    {
        var trimmed = origin?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Contains('?') || trimmed.Contains('#') || trimmed.Contains('@')
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.AbsolutePath != RootPath || uri.Host.Length == 0)
        {
            return null;
        }

        var host = (uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost).ToLowerInvariant();
        if (uri.Scheme == Uri.UriSchemeHttp && !ThisComputer.Contains(host, StringComparer.Ordinal))
        {
            return null;
        }

        var result = uri.Scheme + Uri.SchemeDelimiter + host
            + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return result.Length > MaxLength ? null : result;
    }
}
