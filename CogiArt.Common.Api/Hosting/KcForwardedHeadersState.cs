// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Remembers whether a request in the server mode still carried <c>X-Forwarded-For</c> or <c>X-Forwarded-Proto</c> after the library's
/// forwarded-headers step. The step removes what it applied, so a leftover means the header came from a caller that is not the trusted
/// proxy (a misconfigured proxy trust, or a client that reached the API past the proxy), or the proxy sent more hops than one. Then the
/// client address is the proxy's (or the caller's own), and every client behind that proxy shares one brake key (sign-in brakes, the MCP
/// brake). The flag decays: <see cref="UnprocessedForwardedHeadersSeen"/> is true while the last leftover is younger than
/// <see cref="KcHostingDefaults.ForwardedHeadersLeftoverQuietPeriod"/> (15 minutes), so one stray request (a client that reached the API past
/// the proxy once, or a header a proxy appended) degrades an app's health check (<see cref="KcForwardedHeadersHealthCheck"/>) only for
/// that time, while a lasting misconfiguration keeps it degraded. The first leftover of each episode writes one Warning (no header value).
/// </summary>
/// <param name="loggers">Creates the logger of the area</param>
/// <param name="time">The clock of the quiet period</param>
public sealed class KcForwardedHeadersState(ILoggerFactory loggers, TimeProvider time)
{
    public const string LeftoverWarning =
        "A request still carried X-Forwarded-For or X-Forwarded-Proto after the forwarded-headers step: it did not come from the trusted proxy, or the proxy sent more than one hop. Client addresses are then the proxy's, and every client behind it shares one brake key; check Hosting.UnixSocketPath / Hosting.TrustedProxyNetwork and that the proxy overwrites X-Forwarded-For.";

    private const long NeverSeen = long.MinValue;

    private long _lastSeenTicks = NeverSeen;

    /// <summary>True while the last leftover is younger than the quiet period.</summary>
    public bool UnprocessedForwardedHeadersSeen => IsRecent(Interlocked.Read(ref _lastSeenTicks), time.GetUtcNow().UtcTicks);

    /// <summary>Records a leftover; the first one of an episode (none during the quiet period before) writes the warning.</summary>
    public void Report()
    {
        var now = time.GetUtcNow().UtcTicks;
        var previous = Interlocked.Exchange(ref _lastSeenTicks, now);
        if (!IsRecent(previous, now))
        {
            loggers.CreateLogger(KcHostingDefaults.LogCategory).LogWarning("{HostingWarning}", LeftoverWarning);
        }
    }

    private static bool IsRecent(long lastSeenTicks, long nowTicks) =>
        lastSeenTicks != NeverSeen && nowTicks - lastSeenTicks < KcHostingDefaults.ForwardedHeadersLeftoverQuietPeriod.Ticks;
}
