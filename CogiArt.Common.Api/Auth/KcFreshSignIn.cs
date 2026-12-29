// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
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
/// 401. While the owner signs in at the house, the proof is given there (see <see cref="ProvenAtHouse{TBuilder}"/>). The route must be pinned to the Auth scheme (the library's owner routes are), so the session cookie was read. The route carries <see cref="KcFreshSignInMetadata"/>.
/// </summary>
public static class KcFreshSignIn
{
    public const string HeaderName = "X-Kc-Fresh-Sign-In";
    public const string HeaderValue = "required";

    /// <summary>The header value of a refusal that no proof in this app can lift: it is done at the house, or not at all.</summary>
    public const string NotFromHereValue = "not-from-here";

    /// <summary>The header value of a refusal because the house could not be asked; the same request works once it answers.</summary>
    public const string HouseUnreachableValue = "house-unreachable";

    /// <summary>The header value of a refusal because the step is done on the app's own page (<see cref="KcOwnPage"/>).</summary>
    public const string OwnPageValue = "own-page";

    // Above every body limit of the library's own sensitive routes.
    private const int MaxHeldBodyBytes = 1024 * 1024;

    private const string HouseUnreachableTitle = "The shared sign-in cannot be reached, and this step is confirmed there.";

    private const string NotFromHereTitle = "This is done at the shared sign-in, or not at all for now.";

    /// <summary>
    /// Refuses the route in a session of an owner who signs in at the house, also with a proof given there: for what this app has no
    /// say in then, such as password and authenticator, and for routes whose fresh sign-in is a policy of the app.
    /// </summary>
    public static TBuilder RefusedAtHouse<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcRefusedAtHouseMetadata.Instance).AddEndpointFilter(async (context, next) =>
            (await IsRefusedHereAsync(context.HttpContext, closed: true) ? NotFromHere(context.HttpContext) : null) ?? await next(context));

    /// <summary>
    /// Needs the owner's fresh proof at the house while the owner signs in there, and nothing otherwise. For sensitive routes that ask for
    /// no fresh sign-in; those that do need it by <see cref="RequireFreshOwnerSignIn"/> itself.
    /// </summary>
    public static TBuilder ProvenAtHouse<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcProvenAtHouseMetadata.Instance).AddEndpointFilter(async (context, next) =>
            await RefusalAtHouseAsync(context.HttpContext) ?? await next(context));

    /// <summary>The check of <see cref="ProvenAtHouse{TBuilder}"/> inside a route that needs it only for some of its requests.</summary>
    /// <returns>Null also for an owner who does not sign in at the house</returns>
    internal static async Task<IResult?> RefusalAtHouseAsync(HttpContext http) =>
        await AsksAtHouseAsync(http) ? await RefusalAsync(http) : null;

    /// <returns>True when the session is one whose proof is given at the house, or that takes none at all, or the step is done on the app's own page</returns>
    internal static async ValueTask<bool> AsksAtHouseAsync(HttpContext http) =>
        await IsRefusedHereAsync(http, closed: false) || IsAtHouse(http) || KcOwnPage.IsElsewhere(http);

    /// <summary>
    /// Asks for a fresh sign-in before a step that sends content out: with the Auth area as <see cref="RequireFreshOwnerSignIn"/> does,
    /// without it as <see cref="ProvenAtHouse{TBuilder}"/>.
    /// </summary>
    internal static TBuilder ProvenWhereSignedIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcProvenAtHouseMetadata.Instance).AddEndpointFilter(async (context, next) =>
            (await AsksAsync(context.HttpContext) ? await RefusalAsync(context.HttpContext) : null) ?? await next(context));

    /// <returns>True when such a step needs a proof in this request: always with the Auth area, else as <see cref="AsksAtHouseAsync"/></returns>
    internal static async ValueTask<bool> AsksAsync(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.Enabled || await AsksAtHouseAsync(http);

    private static readonly object Proven = new();

    /// <returns>True when this request was let through on a proof given for it</returns>
    internal static bool IsProven(HttpContext http) => http.Items.ContainsKey(Proven);

    /// <param name="builder">The route (or group) that needs a fresh sign-in</param>
    public static TBuilder RequireFreshOwnerSignIn<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcFreshSignInMetadata.Instance).AddEndpointFilter(async (context, next) =>
            await RefusalAsync(context.HttpContext) ?? await next(context));

    /// <summary>Set by a protected window on its step's request; an app that shows such windows then demands the proof.</summary>
    public const string WindowStepHeaderName = "X-Kc-Window-Step";

    /// <summary>
    /// The demand of a sensitive request for an app that asks for it by a rule of its own, on top of the routes' own rules.
    /// </summary>
    /// <returns>The refusal, or null when the request is proven</returns>
    public static Task<IResult?> DemandAsync(HttpContext http) => RefusalAsync(http);

    /// <summary>
    /// The demand of a sensitive request: the fresh sign-in, or with <see cref="KcAuthOptions.OwnProofPerAction"/> the own proof.
    /// </summary>
    internal static async Task<IResult?> RefusalAsync(HttpContext http)
    {
        // Before the own proof: at the house this app has no password to ask for.
        if (await IsRefusedHereAsync(http, closed: false))
        {
            return NotFromHere(http);
        }

        if (KcOwnPage.Refusal(http) is { } elsewhere)
        {
            return elsewhere;
        }

        if (IsAtHouse(http))
        {
            return await HouseRefusalAsync(http);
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

    private static bool IsAtHouse(HttpContext http) => http.Features.Get<OwnerSessionFeature>() is { AtHouse: true };

    /// <param name="http">The request</param>
    /// <param name="closed">True for a route no proof opens while the owner signs in at the house</param>
    private static async ValueTask<bool> IsRefusedHereAsync(HttpContext http, bool closed)
    {
        if (http.Features.Get<OwnerSessionFeature>() is not { } feature)
        {
            // The library cannot confirm a session of the app's own, so a restricted one gives no proof here.
            return await KcRecoveryRestriction.OfAsync(http) != KcSessionRestriction.None;
        }

        // A restricted session from the source or an emergency link never becomes fresh, at the house or not.
        return feature.Session is { AuthMethod: OwnerAuthMethod.EmergencyLink }
                or { RecoveryRestricted: true, AuthMethod: OwnerAuthMethod.Linked }
            || (feature.AtHouse && (closed || !TakesHouseProof(http)));
    }

    // The proof of the house counts for a time, never for one action.
    private static bool TakesHouseProof(HttpContext http) =>
        http.RequestServices.GetService<IHouseSessionCheck>() is not null
        && !http.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.OwnProofPerAction;

    private static async Task<IResult?> HouseRefusalAsync(HttpContext http)
    {
        if (http.Items.ContainsKey(Proven))
        {
            return null;
        }

        // The content first: while a slow request still arrives, the answer of the house would grow old.
        if ((Refusal(http) ?? await HoldBodyAsync(http) ?? Refusal(http)) is { } refused)
        {
            return refused;
        }

        // The house never calls on its own: a sign-out there is only known by asking now.
        var state = await http.RequestServices.GetRequiredService<IHouseSessionCheck>()
            .AskNowAsync(OwnerSessionFeature.Of(http)!.Id, http.RequestAborted);
        switch (state)
        {
            case HouseSessionState.Holds:
                http.Items[Proven] = true;
                return null;
            case HouseSessionState.Ended:
                return Results.StatusCode(StatusCodes.Status401Unauthorized);
            default:
                return Refused(http, HouseUnreachableValue, HouseUnreachableTitle);
        }
    }

    /// <summary>Reads a JSON body to its end and hands the route the same bytes; another kind of body is left as it is.</summary>
    /// <returns>A 413 when it is larger than any route here takes</returns>
    private static async Task<IResult?> HoldBodyAsync(HttpContext http)
    {
        if (!http.Request.HasJsonContentType())
        {
            return null;
        }

        var body = http.Request.ContentLength > MaxHeldBodyBytes
            ? null
            : await BoundedBodyReader.ReadAsync(http.Request.Body, MaxHeldBodyBytes, http.RequestAborted);
        if (body is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        http.Request.Body = new MemoryStream(body, writable: false);
        return null;
    }

    private static IResult NotFromHere(HttpContext http) => Refused(http, NotFromHereValue, NotFromHereTitle);

    internal static IResult Refused(HttpContext http, string value, string title)
    {
        http.Response.Headers[HeaderName] = value;
        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: title);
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