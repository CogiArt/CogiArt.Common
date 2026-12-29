// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Hosting;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// Maps the owner's routes of the house: read, set, take a waiting value back. The library sets no policy: the app's callback
/// attaches its own by the <see cref="KcEndpointKind"/>.
/// </summary>
public static class ConversationRetentionEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonConversationRetention(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.ConversationRetention.Enabled)
        {
            throw new InvalidOperationException(KcConversationRetentionOptions.NotEnabledMessage);
        }

        configure(
            routes.MapGet(ConversationRetentionRoutes.Retention, async (
                IOwnerConversationRetentionStore store, IOptions<CogiArtCommonOptions> options, HttpContext context,
                CancellationToken cancellationToken) =>
            {
                NoStore(context);
                return await store.ReadAsync(cancellationToken) with
                {
                    ProofPerChange = options.Value.Auth is { Enabled: true, OwnProofPerAction: true },
                };
            }).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(ConversationRetentionRoutes.Retention, SetAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(ConversationRetentionRoutes.MaxBodyBytes)),
            KcEndpointKind.Write);

        configure(
            routes.MapDelete(ConversationRetentionRoutes.Pending, TakeBackAsync).WithWriteKind(KcWriteKind.Ordinary),
            KcEndpointKind.Write);

        return routes;
    }

    private static async Task<IResult> SetAsync(
        HttpContext context, IOwnerConversationRetentionStore store, IServiceProvider services, IOptions<JsonOptions> json,
        OwnerSecurityNotifier notifier, CancellationToken cancellationToken)
    {
        NoStore(context);
        var (input, refusal) = await JsonRequestBody.ReadAsync<ConversationRetentionInput>(
            context.Request, ConversationRetentionRoutes.MaxBodyBytes, json.Value.SerializerOptions,
            ConversationRetentionRoutes.BodyKey, ConversationRetentionRoutes.BodyNotValid, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        try
        {
            var days = input.Days!.Value;
            // Shorter deletes content for good, so it takes a proof; the store says whether this one is shorter.
            var change = await store.SetAsync(days, !await KcFreshSignIn.AsksAsync(context), cancellationToken);
            if (change.ProofNeeded)
            {
                if (await KcFreshSignIn.RefusalAsync(context) is { } unproven)
                {
                    return unproven;
                }

                change = await store.SetAsync(days, true, cancellationToken);
            }

            if (change is { ShorterStartedToWait: true, Told: false })
            {
                // The owner has until the value counts to take back a shortening that was not theirs.
                await notifier.TellAsync(
                    Guid.NewGuid(), OwnerSecurityNoticeKind.ConversationRetentionShortened, days.ToString(CultureInfo.InvariantCulture));
            }

            return change.Stored
                ? Results.NoContent()
                : JsonRequestBody.Refused(ConversationRetentionRoutes.DaysKey, ConversationRetentionRoutes.DaysNotValid);
        }
        finally
        {
            await ReloadAsync(services);
        }
    }

    private static async Task<IResult> TakeBackAsync(
        HttpContext context, IOwnerConversationRetentionStore store, IServiceProvider services, CancellationToken cancellationToken)
    {
        NoStore(context);
        try
        {
            return await store.TakeBackAsync(cancellationToken)
                ? Results.NoContent()
                : Results.Problem(ConversationRetentionRoutes.NothingWaits, statusCode: StatusCodes.Status409Conflict);
        }
        finally
        {
            await ReloadAsync(services);
        }
    }

    // Also after a failure, which may have come after the commit; not with the request's token, which may be cancelled by then.
    private static Task ReloadAsync(IServiceProvider services) =>
        services.GetRequiredService<ConversationRetention>().ReloadAsync(CancellationToken.None);

    private static void NoStore(HttpContext context) => context.Response.Headers.CacheControl = "no-store";
}
