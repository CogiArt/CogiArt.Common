// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Endpoints;

/// <summary>
/// The shape of a configured service address: an absolute http or https URL without user info, query or fragment (a query would be
/// dropped when a route is resolved below it, and it may carry a key). Surrounding spaces are trimmed and a trailing slash is added,
/// so a relative route such as "health" resolves below the address. The rule says nothing about the host: whether a private, LAN or
/// loopback address, or plain http to another machine, is acceptable is the including app's decision, made before it hands the
/// address to the library.
/// </summary>
public static class ServiceAddressRule
{
    private const char PathSeparator = '/';
    private const char QueryStart = '?';
    private const char FragmentStart = '#';

    /// <param name="address">The address as configured</param>
    /// <returns>The normalised address, or null when it has not the shape of a service address</returns>
    public static string? Normalize(string? address)
    {
        var trimmed = address?.Trim();
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Contains(QueryStart)
            || trimmed.Contains(FragmentStart)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        return uri.AbsoluteUri.EndsWith(PathSeparator) ? uri.AbsoluteUri : uri.AbsoluteUri + PathSeparator;
    }
}
