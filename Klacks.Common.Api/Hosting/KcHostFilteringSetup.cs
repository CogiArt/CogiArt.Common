// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// Allows exactly the host of the public origin in the server mode (registered only there) and refuses a request without a host. It runs
/// before the host's own <c>AllowedHosts</c> post-configuration, which fills the list only when it is empty.
/// </summary>
/// <param name="options">The hosting options</param>
public sealed class KcHostFilteringSetup(IOptions<KlacksCommonOptions> options) : IConfigureOptions<HostFilteringOptions>
{
    public void Configure(HostFilteringOptions filtering)
    {
        var host = KcPublicOriginRule.HostOf(options.Value.Hosting.PublicOrigin);
        if (!options.Value.Hosting.IsServer || host is null)
        {
            return;
        }

        filtering.AllowedHosts = [host];
        filtering.AllowEmptyHosts = false;
    }
}
