// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The kinds of the writing routes. Every route that takes more than GET, HEAD, OPTIONS and TRACE states one (<see cref="WithWriteKind"/> or
/// <see cref="KcWriteAttribute"/>); one with a fresh sign-in, a proof at the house or closed to its sessions is
/// <see cref="KcWriteKind.OwnPage"/> whatever it states. Of several marks, for example of a group and its route, the strictest counts. A route without a kind takes no write from
/// <see cref="KcHostingOptions.FrameOrigins"/>. <see cref="Unclassified"/> lists those for an app's guard test. A WebSocket on a GET route
/// needs a kind as well; the list cannot know it.
/// </summary>
public static class KcWriteKinds
{
    /// <param name="builder">The route, group or hub</param>
    /// <param name="kind">Who may call it</param>
    public static TBuilder WithWriteKind<TBuilder>(this TBuilder builder, KcWriteKind kind)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new KcWriteAttribute(kind));

    /// <param name="endpoints">All endpoints of the app (its endpoint data sources)</param>
    /// <returns>The keys (<see cref="KcRecoveryRestriction.RouteKey"/>) of the writing endpoints without a kind, sorted</returns>
    public static IReadOnlyList<string> Unclassified(IEnumerable<Endpoint> endpoints) =>
        endpoints
            .Where(endpoint => TakesWrites(endpoint) && Of(endpoint) is null)
            .Select(KcRecoveryRestriction.RouteKey)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <returns>The strictest of the stated kinds and the one the route's proof implies; null without any</returns>
    internal static KcWriteKind? Of(Endpoint endpoint)
    {
        var metadata = endpoint.Metadata;
        var stated = metadata.GetOrderedMetadata<KcWriteAttribute>().Select(mark => mark.Kind).ToList();
        if (stated.Contains(KcWriteKind.OwnPage)
            || metadata.GetMetadata<KcFreshSignInMetadata>() is not null
            || metadata.GetMetadata<KcProvenAtHouseMetadata>() is not null
            || metadata.GetMetadata<KcRefusedAtHouseMetadata>() is not null)
        {
            return KcWriteKind.OwnPage;
        }

        return stated.Contains(KcWriteKind.Program) ? KcWriteKind.Program : stated.Count > 0 ? KcWriteKind.Ordinary : null;
    }

    private static bool TakesWrites(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods is not { Count: > 0 } methods
        || !methods.All(KcOriginRuleMiddleware.IsSafe);
}
