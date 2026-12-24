// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The origin a browser is sent back to after the house: scheme, host and port only, spelled as a browser spells
/// <c>location.origin</c> (lower case, no default port, punycode), https or http to this computer; in the server mode https only.
/// </summary>
public static class AppLinkReturnOrigin
{
    public const int MaxLength = 500;
    private const string RootPath = "/";

    /// <returns>
    /// What answers behind an origin: the three names of this computer lead to one program on a port, though a browser keeps them
    /// apart.
    /// </returns>
    public static string? Listener(string? origin)
    {
        var normalized = Normalize(origin);
        if (normalized is null)
        {
            return null;
        }

        var uri = new Uri(normalized);
        return KcHostingDefaults.LoopbackHostNames.Contains(uri.Host, StringComparer.Ordinal)
            ? uri.Scheme + Uri.SchemeDelimiter + KcHostingDefaults.LocalhostName + ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : normalized;
    }

    /// <returns>The stored spelling; null when the value is not such an origin</returns>
    public static string? Normalize(string? origin, bool httpsOnly = false)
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
        if (uri.Scheme == Uri.UriSchemeHttp && (httpsOnly || !KcHostingDefaults.LoopbackHostNames.Contains(host, StringComparer.Ordinal)))
        {
            return null;
        }

        var result = uri.Scheme + Uri.SchemeDelimiter + host
            + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return result.Length > MaxLength ? null : result;
    }
}
