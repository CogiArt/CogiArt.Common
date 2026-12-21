// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Makes Kestrel listen on <see cref="KcHostingOptions.UnixSocketPath"/> in the server mode (registered only there). The start check
/// refuses any other configured listener next to it; one added in code is found after the start (bound addresses).
/// </summary>
/// <param name="options">The hosting options</param>
public sealed class KcUnixSocketKestrelSetup(IOptions<CogiArtCommonOptions> options) : IConfigureOptions<KestrelServerOptions>
{
    public void Configure(KestrelServerOptions kestrel)
    {
        var hosting = options.Value.Hosting;
        if (hosting.IsServer && !string.IsNullOrWhiteSpace(hosting.UnixSocketPath))
        {
            kestrel.ListenUnixSocket(hosting.UnixSocketPath);
        }
    }
}
