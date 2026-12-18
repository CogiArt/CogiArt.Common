// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// Remembers whether a request in the server mode still carried <c>X-Forwarded-For</c> or <c>X-Forwarded-Proto</c> after the library's
/// forwarded-headers step. The step removes what it applied, so a leftover means the header came from a caller that is not the trusted
/// proxy (a misconfigured proxy trust, or a client that reached the API past the proxy), or the proxy sent more hops than one. Then the
/// client address is the proxy's (or the caller's own), and every client behind that proxy shares one brake key (sign-in brakes, the MCP
/// brake). The first such request writes one Warning per process (no header value); <see cref="UnprocessedForwardedHeadersSeen"/> stays
/// true for an app's health check (<see cref="KcForwardedHeadersHealthCheck"/>).
/// </summary>
/// <param name="loggers">Creates the logger of the area</param>
public sealed class KcForwardedHeadersState(ILoggerFactory loggers)
{
    public const string LeftoverWarning =
        "A request still carried X-Forwarded-For or X-Forwarded-Proto after the forwarded-headers step: it did not come from the trusted proxy, or the proxy sent more than one hop. Client addresses are then the proxy's, and every client behind it shares one brake key; check Hosting.UnixSocketPath / Hosting.TrustedProxyNetwork and that the proxy overwrites X-Forwarded-For.";

    private int _seen;

    public bool UnprocessedForwardedHeadersSeen => Volatile.Read(ref _seen) != 0;

    /// <summary>Records a leftover; the first one writes the warning.</summary>
    public void Report()
    {
        if (Interlocked.Exchange(ref _seen, 1) == 0)
        {
            loggers.CreateLogger(KcHostingDefaults.LogCategory).LogWarning("{HostingWarning}", LeftoverWarning);
        }
    }
}
