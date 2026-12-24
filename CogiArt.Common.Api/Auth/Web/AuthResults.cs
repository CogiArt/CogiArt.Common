// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>Answers shared by the session routes.</summary>
public static class AuthResults
{
    /// <summary>429 with <c>Retry-After</c> in whole seconds (at least one).</summary>
    /// <param name="context">The request</param>
    /// <param name="retryAfter">How long the lock still lasts</param>
    public static IResult TooManyAttempts(HttpContext context, TimeSpan retryAfter)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        return Results.StatusCode(StatusCodes.Status429TooManyRequests);
    }

    /// <summary>
    /// For a write refused under the lock of the owner row: 401 when the session ended meanwhile, 409 when it holds and only the
    /// credential version moved.
    /// </summary>
    /// <param name="context">The request</param>
    /// <param name="sessionId">The session of the request</param>
    /// <param name="cancellationToken">Cancels</param>
    /// <param name="moved">The 409 of this route; null gives an empty one</param>
    internal static async Task<IResult> SessionChangedAsync(
        HttpContext context, Guid sessionId, CancellationToken cancellationToken, IResult? moved = null)
    {
        var now = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        return await context.RequestServices.GetRequiredService<IOwnerSessionRepository>().IsActiveAsync(sessionId, now, cancellationToken)
            ? moved ?? Results.Conflict()
            : Results.Unauthorized();
    }
}