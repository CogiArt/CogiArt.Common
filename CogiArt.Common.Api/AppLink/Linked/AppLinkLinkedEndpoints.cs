// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Maps the linked side: status, the copied picture, connect with a code, preview, apply, adopt, the answer about the default model, refresh and disconnect, all pinned to the owner scheme.
/// Connect, apply and adopt decide where prompts may go and need a fresh sign-in (<see cref="KcAppLinkFreshSignIn"/>). The app's callback attaches its policy by
/// <see cref="KcEndpointKind"/>. With the library's own sessions a new link is stored only while the session holds: 401 when it ended
/// meanwhile, 409 with a <c>code</c> when only the owner's sign-in changed.
/// Connect and apply are refused while the provider settings are locked. No answer holds a key, a token
/// or a code, and every answer carries <c>Cache-Control: no-store</c>.
/// </summary>
public static class AppLinkLinkedEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonAppLinkLinked(
        this IEndpointRouteBuilder routes, string ownerScheme, KcAppLinkFreshSignIn freshSignIn,
        Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.LinkedEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.LinkedNotEnabledMessage);
        }

        AppLinkOwnerRoutes.Require(routes, options, ownerScheme, freshSignIn);
        var appRules = configure;
        configure = KcOwnerEndpoints.Marked<RouteHandlerBuilder>((builder, kind) =>
        {
            AppLinkOwnerRoutes.Pin(builder, ownerScheme);
            builder.AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
                return await next(context);
            });
            appRules(builder, kind);
        });

        configure(
            routes.MapGet(AppLinkRoutes.Source, (AppLinkLinkedService service, CancellationToken cancellationToken) =>
                service.StatusAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapGet(AppLinkRoutes.SourcePicture, PictureAsync).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        var librarySessions = OwnerSessionHold.AppliesToOrWarn(
            routes.ServiceProvider, options.Auth, ownerScheme, typeof(AppLinkLinkedEndpoints), "the linked app's link routes");
        var connect = routes.MapPost(
            AppLinkRoutes.Source,
            (HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
                ConnectAsync(request, service, json, librarySessions, cancellationToken));
        configure(connect, KcEndpointKind.SecretWrite);
        connect.AddEndpointFilter<ProviderSettingsLockFilter>();
        AppLinkOwnerRoutes.DemandFreshSignIn(connect, freshSignIn);

        configure(routes.MapGet(AppLinkRoutes.SourcePreview, PreviewAsync), KcEndpointKind.Read);

        var apply = routes.MapPost(AppLinkRoutes.SourceApply, ApplyAsync);
        configure(apply, KcEndpointKind.Destructive);
        apply.AddEndpointFilter<ProviderSettingsLockFilter>();
        AppLinkOwnerRoutes.DemandFreshSignIn(apply, freshSignIn);
        apply.AllowPasskeyProof();

        var adopt = routes.MapPost(AppLinkRoutes.SourceAdopt, AdoptAsync);
        configure(adopt, KcEndpointKind.Destructive);
        adopt.AddEndpointFilter<ProviderSettingsLockFilter>();
        AppLinkOwnerRoutes.DemandFreshSignIn(adopt, freshSignIn);
        adopt.AllowPasskeyProof();

        var confirmHost = routes.MapPost(AppLinkRoutes.SourceConfirmHost, ConfirmHostAsync);
        configure(confirmHost, KcEndpointKind.Write);
        confirmHost.AddEndpointFilter<ProviderSettingsLockFilter>();
        AppLinkOwnerRoutes.DemandFreshSignIn(confirmHost, freshSignIn);
        confirmHost.AllowPasskeyProof();

        var answerDefault = routes.MapPost(AppLinkRoutes.SourceDefault, AnswerDefaultAsync).WithWriteKind(KcWriteKind.Ordinary);
        configure(answerDefault, KcEndpointKind.Write);
        answerDefault.AddEndpointFilter<ProviderSettingsLockFilter>();

        configure(
            routes.MapPost(AppLinkRoutes.SourceRefresh, (AppLinkLinkedService service, CancellationToken cancellationToken) =>
                service.RefreshAsync(cancellationToken)).WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        var disconnect = routes.MapDelete(AppLinkRoutes.Source, async (AppLinkLinkedService service, CancellationToken cancellationToken) =>
            await service.DisconnectAsync(cancellationToken) switch
            {
                null => Results.NotFound(),
                { StillListedAtSource: true } stillListed => Results.Ok(stillListed),
                _ => Results.NoContent(),
            });
        configure(disconnect, KcEndpointKind.Destructive);
        // After the app's own rules, so a request they refuse never asks for a proof.
        disconnect.ProvenAtHouse();
        return routes;
    }

    private static async Task<IResult> ConnectAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, bool librarySessions, CancellationToken cancellationToken)
    {
        // Read first: whatever changes from here on, also while the source is asked, is found when the link is stored.
        var session = librarySessions ? await OwnerSessionHold.ReadAsync(request.HttpContext, cancellationToken) : null;
        if (librarySessions && session is null)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<AppLinkCodeInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var connected = session is null
            ? await service.ConnectAsync(input.Code, replace: false, cancellationToken)
            : await service.ConnectWhileAsync(input.Code, replace: false, session.StoreAsync, cancellationToken);
        if (connected is null)
        {
            return await session!.ChangedAsync(cancellationToken);
        }

        var outcome = connected.Outcome;
        return outcome == AppLinkOutcome.Done
            ? Results.Ok(await service.StatusAsync(cancellationToken))
            : Refused(outcome);
    }

    private static async Task<IResult> PictureAsync(
        HttpContext context, AppLinkLinkedService service, CancellationToken cancellationToken)
    {
        if (await service.PictureAsync(cancellationToken) is not { } content)
        {
            return Results.NotFound();
        }

        context.Response.Headers.XContentTypeOptions = KcSecurityHeadersMiddleware.ContentTypeOptions;
        return Results.Bytes(content, MediaTypeNames.Image.Jpeg);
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

    private static async Task<IResult> AdoptAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<AppLinkAdoptInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var chosen = input.Providers!.OfType<AppLinkAdoptedProvider>().ToList();
        if (chosen.Count != input.Providers!.Count)
        {
            return JsonRequestBody.Refused(AppLinkErrorTexts.BodyKey, AppLinkErrorTexts.BodyNotValid);
        }

        var adoption = await service.AdoptAsync(chosen, cancellationToken);
        return adoption switch
        {
            { Outcome: not AppLinkOutcome.Done } => Refused(adoption.Outcome),
            { StillListedAtSource: true } => Results.Ok(new AppLinkDisconnected(true)),
            _ => Results.NoContent(),
        };
    }

    private static async Task<IResult> ConfirmHostAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<AppLinkConfirmHostInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (!await service.ConfirmHostAsync(input.ProviderId, input.Host, cancellationToken))
        {
            return Refused(AppLinkOutcome.PreviewOutdated);
        }

        await CloudConsentLog.RecordAsync(request.HttpContext);
        return Results.Ok(await service.StatusAsync(cancellationToken));
    }

    private static async Task<IResult> AnswerDefaultAsync(
        HttpRequest request, AppLinkLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<AppLinkDefaultInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (input.Adopt!.Value && await KcFreshSignIn.RefusalAtHouseAsync(request.HttpContext) is { } unproven)
        {
            return unproven;
        }

        var outcome = await service.AnswerDefaultAsync(input.ModelId, input.Provider, input.Host, input.Adopt.Value, cancellationToken);
        if (outcome == AppLinkOutcome.Done && input.Adopt.Value)
        {
            await CloudConsentLog.RecordAsync(request.HttpContext);
        }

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
            AppLinkOutcome.NothingChosen => (StatusCodes.Status400BadRequest, AppLinkErrorTexts.NothingChosenTitle),
            AppLinkOutcome.OwnProviders => (StatusCodes.Status409Conflict, AppLinkErrorTexts.OwnProvidersTitle),
            AppLinkOutcome.Busy => (StatusCodes.Status409Conflict, AppLinkErrorTexts.BusyTitle),
            AppLinkOutcome.ApplyFailed => (StatusCodes.Status500InternalServerError, AppLinkErrorTexts.ApplyFailedTitle),
            _ => (StatusCodes.Status409Conflict, AppLinkErrorTexts.NotConnectedTitle),
        };
        return Results.Problem(statusCode: status, title: title);
    }
}
