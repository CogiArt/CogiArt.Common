// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The one rule for the source's address: https with the normal certificate check, or http to this computer only; no user info, query
/// or fragment. The result ends with a slash, so the link routes resolve below it.
/// </summary>
public static class AppLinkAddressRule
{
    public const int MaxLength = 500;

    /// <returns>The normalised address, or null when it is refused</returns>
    public static string? Normalize(string? address)
    {
        var normalized = ServiceAddressRule.Normalize(address);
        if (normalized is null || normalized.Length > MaxLength)
        {
            return null;
        }

        var uri = new Uri(normalized);
        return uri.Scheme == Uri.UriSchemeHttps || LocalMachineHostRule.IsThisMachine(uri.DnsSafeHost) ? normalized : null;
    }
}
