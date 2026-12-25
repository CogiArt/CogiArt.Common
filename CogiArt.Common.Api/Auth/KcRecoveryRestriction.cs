// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// The recovery restriction: a session opened with a recovery code (<c>owner_session.recovery_restricted</c>, fixed at the open) may read
/// and do normal work, but is refused everything that would outlast the owner's return (password, setting up, replacing or removing the
/// authenticator, new recovery codes, MCP tokens, keys, deletions). It fails closed: the gate (<see cref="RequireUnrestrictedOwnerSession"/>) refuses such a session on
/// every endpoint that does not carry <see cref="AllowRecoveryRestrictedSession"/>, with 403, <see cref="HeaderName"/> =
/// <see cref="HeaderValue"/> and no body; it runs before the freshness check, so a refused request never carries the fresh-sign-in mark (no
/// step-up lifts the restriction). Every owner route of the library carries the gate; an app puts it on its own routes, best on the group
/// that holds them, and lets single routes through with <see cref="AllowRecoveryRestrictedSession"/>. For a
/// session of the app's own the gate asks <see cref="IAppSessionRestriction"/>. Without a session (another scheme) the route's own
/// authorization decides. <see cref="Ungated"/> lists the
/// endpoints that need authorization but carry no gate, for an app's guard test.
/// </summary>
public static class KcRecoveryRestriction
{
    public const string HeaderName = "X-Kc-Restricted";
    public const string HeaderValue = "recovery";

    private const string MethodSeparator = ",";
    private const string KeySeparator = " ";

    /// <param name="builder">The route (or group) a restricted session must not use, apart from routes allowed one by one</param>
    public static TBuilder RequireUnrestrictedOwnerSession<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcRecoveryGateMetadata.Instance).AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (await OfAsync(http) is var restriction and not KcSessionRestriction.None
                && http.GetEndpoint()?.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is var allowed
                && (allowed is null || (!allowed.AlsoEmergencyLink && restriction == KcSessionRestriction.EmergencyLink)))
            {
                http.Response.Headers[HeaderName] = HeaderValue;
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            return await next(context);
        });

    /// <param name="http">The current request</param>
    /// <returns>The restriction of its session, one of the Auth area or of the app's own</returns>
    internal static async ValueTask<KcSessionRestriction> OfAsync(HttpContext http)
    {
        if (OwnerSessionFeature.Of(http) is { } session)
        {
            return !session.RecoveryRestricted ? KcSessionRestriction.None
                : session.AuthMethod == OwnerAuthMethod.EmergencyLink ? KcSessionRestriction.EmergencyLink
                : KcSessionRestriction.Recovery;
        }

        if (http.RequestServices.GetService<IAppSessionRestriction>() is not { } app)
        {
            return KcSessionRestriction.None;
        }

        var restriction = await app.OfAsync(http);
        return restriction is KcSessionRestriction.None or KcSessionRestriction.Recovery ? restriction : KcSessionRestriction.EmergencyLink;
    }

    /// <param name="builder">The route a restricted session may use although its group or area carries the gate</param>
    public static TBuilder AllowRecoveryRestrictedSession<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcRecoveryAllowedMetadata.Instance);

    /// <summary>As <see cref="AllowRecoveryRestrictedSession"/>, but the session of an emergency link stays refused.</summary>
    /// <param name="builder">The route</param>
    public static TBuilder AllowRecoveryRestrictedSessionExceptEmergencyLink<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(KcRecoveryAllowedMetadata.ExceptEmergencyLink);

    /// <param name="endpoints">The app's endpoints (its endpoint data sources)</param>
    /// <param name="ownerScheme">The owner's session scheme (<see cref="KcAuthOptions.SchemeName"/>); an endpoint pinned only to other schemes
    /// (an MCP token, a device token) is left out, one without a named scheme counts</param>
    /// <returns>The keys (<see cref="RouteKey"/>) of the endpoints that need authorization and carry no recovery gate, sorted</returns>
    public static IReadOnlyList<string> Ungated(IEnumerable<Endpoint> endpoints, string ownerScheme) =>
        endpoints
            .Where(endpoint => RequiresAuthorization(endpoint)
                && !PinnedToOtherSchemes(endpoint, ownerScheme)
                && endpoint.Metadata.GetMetadata<KcRecoveryGateMetadata>() is null)
            .Select(RouteKey)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <param name="endpoints">The app's endpoints</param>
    /// <returns>The gated endpoints the session of an emergency link must not reach; an app with sessions of its own refuses it there itself</returns>
    public static IReadOnlyList<Endpoint> ClosedToEmergencyLink(IEnumerable<Endpoint> endpoints) =>
        endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<KcRecoveryGateMetadata>() is not null
            && endpoint.Metadata.GetMetadata<KcRecoveryAllowedMetadata>() is not { AlsoEmergencyLink: true }).ToList();

    /// <param name="endpoint">An endpoint of the app</param>
    /// <returns>Whether it carries an authorization requirement (an authorize entry or a policy) and no allow-anonymous</returns>
    public static bool RequiresAuthorization(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
        && (endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 || endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is not null);

    private static bool PinnedToOtherSchemes(Endpoint endpoint, string ownerScheme)
    {
        var named = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => data.AuthenticationSchemes)
            .Where(schemes => !string.IsNullOrWhiteSpace(schemes))
            .ToList();
        return named.Count > 0
            && named.All(schemes => !schemes!.Split(MethodSeparator, StringSplitOptions.TrimEntries).Contains(ownerScheme, StringComparer.Ordinal));
    }

    /// <param name="endpoint">An endpoint of the app</param>
    /// <returns>Its HTTP methods and route pattern, e.g. <c>POST api/mcp/tokens</c></returns>
    public static string RouteKey(Endpoint endpoint)
    {
        var methods = string.Join(MethodSeparator, endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []);
        var pattern = endpoint is RouteEndpoint route ? route.RoutePattern.RawText ?? endpoint.DisplayName : endpoint.DisplayName;
        return methods + KeySeparator + pattern;
    }
}
