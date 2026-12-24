// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Auth;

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

    /// <summary>The header value of a refusal that no proof in this app can lift: it is done at the house, or not at all.</summary>
    public const string NotFromHereValue = "not-from-here";

    private const string NotFromHereTitle = "This is done at the shared sign-in, or not at all for now.";

    /// <summary>
    /// Refuses the route in a session of an owner who signs in at the house. For sensitive routes that ask for no fresh sign-in;
    /// those that do are refused by <see cref="RequireFreshOwnerSignIn"/> itself.
    /// </summary>
    public static TBuilder RefusedAtHouse<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcRefusedAtHouseMetadata.Instance).AddEndpointFilter(async (context, next) =>
            NotFromHere(context.HttpContext) ?? await next(context));

    private static readonly object Proven = new();

    /// <param name="builder">The route (or group) that needs a fresh sign-in</param>
    public static TBuilder RequireFreshOwnerSignIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcFreshSignInMetadata.Instance).AddEndpointFilter(async (context, next) =>
            await RefusalAsync(context.HttpContext) ?? await next(context));

    /// <summary>
    /// The demand of a sensitive request: the fresh sign-in, or with <see cref="KcAuthOptions.OwnProofPerAction"/> the own proof.
    /// </summary>
    internal static async Task<IResult?> RefusalAsync(HttpContext http)
    {
        // Before the own proof: at the house this app has no password to ask for.
        if (NotFromHere(http) is { } elsewhere)
        {
            return elsewhere;
        }

        if (!http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.OwnProofPerAction)
        {
            return Refusal(http);
        }

        // A code works once: a request several parts ask about is proven once.
        if (http.Items.ContainsKey(Proven) || http.GetEndpoint()?.Metadata.GetMetadata<KcOwnProofExemptMetadata>() is not null)
        {
            return null;
        }

        var refusal = await http.RequestServices.GetRequiredService<OwnProofGate>().RefusalAsync(http);
        if (refusal is null)
        {
            http.Items[Proven] = true;
        }

        return refusal;
    }

    private static IResult? NotFromHere(HttpContext http)
    {
        // A restricted session from the source or an emergency link never becomes fresh, at the house or not.
        if (http.Features.Get<OwnerSessionFeature>() is not { } feature
            || (!feature.AtHouse
                && feature.Session is not { RecoveryRestricted: true, AuthMethod: OwnerAuthMethod.Linked or OwnerAuthMethod.EmergencyLink }))
        {
            return null;
        }

        http.Response.Headers[HeaderName] = NotFromHereValue;
        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: NotFromHereTitle);
    }

    /// <summary>The same check inside a route that needs a fresh sign-in only for some of its requests.</summary>
    /// <param name="http">The request</param>
    /// <returns>Null when the owner's session is fresh, otherwise the 401 or 403 answer (with the header set)</returns>
    private static IResult? Refusal(HttpContext http)
    {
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

        return null;
    }
}