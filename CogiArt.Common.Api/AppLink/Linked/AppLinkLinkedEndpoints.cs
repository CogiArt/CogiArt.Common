// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Llm;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Maps the linked side: status, connect with a code (<see cref="KcEndpointKind.SecretWrite"/>: it decides where prompts may go, so
/// the app should demand a fresh sign-in), preview, apply, refresh and disconnect. The app's callback attaches its policy by
/// <see cref="KcEndpointKind"/>. Connect and apply are refused while the provider settings are locked. No answer holds a key, a token
/// or a code, and every answer carries <c>Cache-Control: no-store</c>.
/// </summary>
public static class AppLinkLinkedEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonAppLinkLinked(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AppLink.LinkedEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.LinkedNotEnabledMessage);
        }

        var group = routes.MapGroup(string.Empty);
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
            return await next(context);
        });
        configure(
            group.MapGet(AppLinkRoutes.Source, (AppLinkLinkedService service, CancellationToken cancellationToken) =>
                service.StatusAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        var connect = group.MapPost(AppLinkRoutes.Source, ConnectAsync);
        configure(connect, KcEndpointKind.SecretWrite);
        connect.AddEndpointFilter<ProviderSettingsLockFilter>();

        configure(group.MapGet(AppLinkRoutes.SourcePreview, PreviewAsync), KcEndpointKind.Read);

        var apply = group.MapPost(AppLinkRoutes.SourceApply, ApplyAsync);
        configure(apply, KcEndpointKind.Destructive);
        apply.AddEndpointFilter<ProviderSettingsLockFilter>();

        configure(
            group.MapPost(AppLinkRoutes.SourceRefresh, (AppLinkLinkedService service, CancellationToken cancellationToken) =>
                service.RefreshAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        configure(
            group.MapDelete(AppLinkRoutes.Source, async (AppLinkLinkedService service, CancellationToken cancellationToken) =>
                await service.DisconnectAsync(cancellationToken) ? Results.NoContent() : Results.NotFound()),
            KcEndpointKind.Destructive);
        return routes;
    }

    private static async Task<IResult> ConnectAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<AppLinkCodeInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var outcome = await service.ConnectAsync(input.Code, cancellationToken);
        return outcome == AppLinkOutcome.Done
            ? Results.Ok(await service.StatusAsync(cancellationToken))
            : Refused(outcome);
    }

    private static async Task<IResult> PreviewAsync(AppLinkLinkedService service, CancellationToken cancellationToken)
    {
        var result = await service.PreviewAsync(cancellationToken);
        return result.Preview is null ? Refused(result.Outcome) : Results.Ok(result.Preview);
    }

    private static async Task<IResult> ApplyAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<AppLinkApplyInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var outcome = await service.ApplyAsync(input.ContentTag, cancellationToken);
        return outcome == AppLinkOutcome.Done
            ? Results.Ok(await service.StatusAsync(cancellationToken))
            : Refused(outcome);
    }

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, AppLinkLimits.MaxExchangeBodyBytes, json.Value.SerializerOptions, AppLinkErrorTexts.BodyKey,
            AppLinkErrorTexts.BodyNotValid, cancellationToken);

    private static IResult Refused(AppLinkOutcome outcome)
    {
        var (status, title) = outcome switch
        {
            AppLinkOutcome.CodeNotValid => (StatusCodes.Status400BadRequest, AppLinkErrorTexts.CodeNotValidTitle),
            AppLinkOutcome.CodeRefused => (StatusCodes.Status409Conflict, AppLinkErrorTexts.CodeRefusedTitle),
            AppLinkOutcome.SourceUnreachable => (StatusCodes.Status502BadGateway, AppLinkErrorTexts.SourceUnreachableTitle),
            AppLinkOutcome.SourceAnswerNotValid => (StatusCodes.Status502BadGateway, AppLinkErrorTexts.SourceAnswerNotValidTitle),
            AppLinkOutcome.AlreadyConnected => (StatusCodes.Status409Conflict, AppLinkErrorTexts.AlreadyConnectedTitle),
            AppLinkOutcome.PreviewOutdated => (StatusCodes.Status409Conflict, AppLinkErrorTexts.PreviewOutdatedTitle),
            AppLinkOutcome.Busy => (StatusCodes.Status409Conflict, AppLinkErrorTexts.BusyTitle),
            AppLinkOutcome.ApplyFailed => (StatusCodes.Status500InternalServerError, AppLinkErrorTexts.ApplyFailedTitle),
            _ => (StatusCodes.Status409Conflict, AppLinkErrorTexts.NotConnectedTitle),
        };
        return Results.Problem(statusCode: status, title: title);
    }
}
