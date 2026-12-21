// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Microsoft.AspNetCore.Http;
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
}