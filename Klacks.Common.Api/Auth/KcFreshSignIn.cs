// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Common.Api.Auth;

/// <summary>
/// The step-up policy for sensitive actions, as an endpoint filter the app puts on its own routes (and the library on the password
/// change, the second-factor routes and, with the MCP area, the token creation): the owner's session must have signed in or stepped up
/// within <see cref="OwnerSessionDefaults.FreshMinutes"/> minutes, otherwise the answer is 403 with <see cref="HeaderName"/> =
/// <see cref="HeaderValue"/>, so the UI can tell it from any other 403 and offer the step-up. Without a validated session the answer is
/// 401. The route must be pinned to the Auth scheme (the library's owner routes are), so the session cookie was read. The route carries <see cref="KcFreshSignInMetadata"/>.
/// </summary>
public static class KcFreshSignIn
{
    public const string HeaderName = "X-Kc-Fresh-Sign-In";
    public const string HeaderValue = "required";

    /// <param name="builder">The route (or group) that needs a fresh sign-in</param>
    public static TBuilder RequireFreshOwnerSignIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcFreshSignInMetadata.Instance).AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (OwnerSessionFeature.Of(http) is not { } session)
            {
                return Results.StatusCode(StatusCodes.Status401Unauthorized);
            }

            var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
            if (!OwnerSessionDefaults.IsFresh(session.AuthenticatedUtc, now))
            {
                http.Response.Headers[HeaderName] = HeaderValue;
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            return await next(context);
        });
}