// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Threading.RateLimiting;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// The flood limit of the session routes that check a password or a code (both modes): at most <see cref="PermitsPerWindow"/> requests per
/// client address (IPv6 by its /64 network, an unknown address in one shared window) in <see cref="WindowSeconds"/> seconds, without a
/// queue. It runs as an endpoint filter before the body is read, so a flood never reaches the persistent brake or the password hash, and
/// needs no <c>UseRateLimiter</c> of the app. It counts every request, right or wrong, and forgets everything on a restart (idle windows
/// are dropped by the limiter). A refused request is 429 with <c>Retry-After</c> in whole seconds.
/// </summary>
public sealed class KcAuthFloodGate : IDisposable
{
    public const int PermitsPerWindow = 30;
    public const int WindowSeconds = 60;
    public const string PartitionPrefix = "rl:";

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = PermitsPerWindow,
            Window = TimeSpan.FromSeconds(WindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true,
        }));

    /// <summary>The endpoint filter: refuses a request over the limit of its address.</summary>
    public async ValueTask<object?> FilterAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var key = AuthThrottleCounters.AddressKey(SignInDeviceReader.Read(http).Ip, PartitionPrefix);
        using var lease = _limiter.AttemptAcquire(key);
        if (lease.IsAcquired)
        {
            return await next(context);
        }

        var retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.FromSeconds(WindowSeconds);
        http.Response.Headers[HeaderNames.RetryAfter] = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return Results.StatusCode(StatusCodes.Status429TooManyRequests);
    }

    public void Dispose() => _limiter.Dispose();
}