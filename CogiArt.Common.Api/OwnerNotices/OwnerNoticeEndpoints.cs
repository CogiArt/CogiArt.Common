// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>
/// Maps the open notices of the owner. A session opened with a recovery code reads them and cannot mark them as seen; they are marked
/// on the app's own page (<see cref="KcOwnPage"/>). The library sets no policy: the app's callback attaches its own by the <see cref="KcEndpointKind"/>.
/// </summary>
public static class OwnerNoticeEndpoints
{
    private const int Shown = 5;

    /// <param name="routes">The route builder that receives the routes</param>
    /// <param name="configure">Attaches the app's policy and write guard to each route</param>
    public static IEndpointRouteBuilder MapCogiArtCommonOwnerNotices(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.OwnerNotices.Enabled)
        {
            throw new InvalidOperationException(KcOwnerNoticesOptions.NotEnabledMessage);
        }

        configure(
            routes.MapGet(OwnerNoticeRoutes.Notices, (IOwnerNoticeStore store, CancellationToken cancellationToken) =>
                store.ReadOpenAsync(Shown, cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPost(OwnerNoticeRoutes.Seen, SeenAsync).RequireOwnPage()
                .WithMetadata(new RequestSizeLimitAttribute(OwnerNoticeRoutes.MaxSeenBodyBytes)),
            KcEndpointKind.Write);

        return routes;
    }

    private static async Task<IResult> SeenAsync(
        HttpRequest request, IOwnerNoticeStore store, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<OwnerNoticesSeenInput>(
            request, OwnerNoticeRoutes.MaxSeenBodyBytes, json.Value.SerializerOptions, OwnerNoticeRoutes.BodyKey,
            OwnerNoticeRoutes.BodyNotValid, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        await store.MarkSeenAsync(input.Ids!);
        return Results.NoContent();
    }
}
