// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Allows exactly the host of the public origin in the server mode, and in the local mode (unless
/// <see cref="KcHostingOptions.LocalHostFilteringEnabled"/> is off) this computer's names (localhost, 127.0.0.1, [::1]; not with
/// <see cref="KcHostingOptions.OmitLoopbackHosts"/>) and, with <see cref="KcHostingOptions.AllowLanAccess"/>, the LAN hosts
/// (<see cref="KcAllowedOrigins.LocalHosts"/>); both refuse a request without a host. It runs
/// before the host's own <c>AllowedHosts</c> post-configuration, which fills the list only when it is empty.
/// </summary>
/// <param name="options">The hosting options</param>
public sealed class KcHostFilteringSetup(IOptions<CogiArtCommonOptions> options) : IConfigureOptions<HostFilteringOptions>
{
    public void Configure(HostFilteringOptions filtering)
    {
        var hosting = options.Value.Hosting;
        if (!hosting.IsServer)
        {
            if (hosting.LocalHostFilteringEnabled)
            {
                filtering.AllowedHosts = KcAllowedOrigins.LocalHosts(hosting).ToList();
                filtering.AllowEmptyHosts = false;
            }

            return;
        }

        var host = KcPublicOriginRule.HostOf(hosting.PublicOrigin);
        if (host is null)
        {
            return;
        }

        filtering.AllowedHosts = [host];
        filtering.AllowEmptyHosts = false;
    }
}
