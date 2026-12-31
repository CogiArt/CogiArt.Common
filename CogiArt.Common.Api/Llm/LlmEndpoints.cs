// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using System.Globalization;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Audit;
using CogiArt.Common.Api.Llm.Discovery;
using CogiArt.Common.Api.Llm.Outgoing;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Llm.Usage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// Maps the LLM area: providers with their key (create, change, delete, discover), models, the default model, the model update and
/// its log, the lock state, the model per task and the count of today's calls (<c>counted</c> false when the app does not count). Keys are accepted and never returned. A body is read by the route itself (JSON only,
/// 415 otherwise; 413 over <see cref="LlmFieldLimits.MaxProviderBodyBytes"/>, or <see cref="LlmFieldLimits.MaxTaskBodyBytes"/> for a
/// task, before it is read when the length says so and never read beyond it). A refusal of a rule is a 400 with the problem-details key
/// of the field (<c>BaseUrl</c> for an endpoint that is not allowed, <c>ProviderName</c> for a name that is empty after cleaning,
/// <c>Limit</c> for a log limit outside 1 to 100, <c>ModelId</c> for a task's model id that is not addressable); an unknown provider,
/// model or task is a 404 and a refused state change a 409 (a duplicate id, the default model, a running model update, a model that is
/// not usable for a task, or a change to a provider or model a linked source manages: title
/// <see cref="LlmErrorTexts.ManagedElsewhereTitle"/>). A stored endpoint change (create, or a new address or key requirement) is told to the app's
/// <see cref="ILlmProviderChangeAudit"/>. While <see cref="KcLlmOptions.ProviderSettingsLocked"/> is on, creating, changing, deleting
/// and discovering providers answer 403 (<see cref="ProviderSettingsLockFilter"/>, added after the app's callback); reading, the model
/// update and the model choice stay open. With the library's Auth area, adding a provider, a change that sends a new address or a
/// new key, and switching an internet provider on need a fresh sign-in (<see cref="KcFreshSignIn"/>); an app with own sessions demands
/// that in its callback. So does the first internet model of a task that corrects dictated texts. While the owner signs in at the
/// house, the proof is given there, and it is needed too for every change after which a model on the internet answers where a local one or none did, or one of the house where an own one did (<see cref="LlmOutgoingCheck"/>).
/// <c>POST providers/discover</c> takes no body or an empty one as "no web search". The library
/// sets no policy: the app's callback attaches its own by the <see cref="KcEndpointKind"/>. Mapping needs the LLM area switched on
/// (<see cref="KcLlmOptions.Enabled"/>), else it stops with <see cref="KcLlmOptions.AreaNotEnabledMessage"/>.
/// </summary>
public static class LlmEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonLlm(
        this IEndpointRouteBuilder routes,
        Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        var options = routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.Llm.Enabled)
        {
            throw new InvalidOperationException(KcLlmOptions.AreaNotEnabledMessage);
        }

        configure(
            routes.MapGet(LlmRoutes.Providers, (LlmProviderService service, CancellationToken cancellationToken) =>
                service.ListAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        var create = routes.MapPost(LlmRoutes.Providers, CreateProviderAsync)
            .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxProviderBodyBytes));
        Locked(create, KcEndpointKind.SecretWrite, configure);
        if (options.Auth.Enabled)
        {
            create.RequireFreshOwnerSignIn().AllowPasskeyProof();
        }
        else
        {
            create.RequireOwnPage();
        }

        Locked(
            routes.MapPost(LlmRoutes.DiscoverProviders, DiscoverProvidersAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxProviderBodyBytes)).AllowRecoveryRestrictedSessionExceptEmergencyLink(),
            KcEndpointKind.Write,
            configure);

        Locked(
            routes.MapPut(LlmRoutes.Provider, UpdateProviderAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxProviderBodyBytes)),
            KcEndpointKind.SecretWrite,
            configure);

        Locked(routes.MapDelete(LlmRoutes.Provider, DeleteProviderAsync).AllowPasskeyProof().RequireOwnPage(), KcEndpointKind.Destructive, configure);

        configure(
            routes.MapGet(LlmRoutes.Administration, (IOptions<CogiArtCommonOptions> options, LlmEndpointPolicy policy) =>
                new LlmAdministrationSummary(
                    options.Value.Llm.ProviderSettingsLocked, policy.AllowKeyOverPlainHttp, AsksOwnProofPerChange(options.Value))).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapGet(LlmRoutes.UsageToday, (LlmDailyUsageReader reader, CancellationToken cancellationToken) =>
                reader.TodayAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapGet(LlmRoutes.Models, (LlmModelService service, CancellationToken cancellationToken) =>
                service.ListAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPost(LlmRoutes.Models, AddModelAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxProviderBodyBytes)).AllowRecoveryRestrictedSessionExceptEmergencyLink(),
            KcEndpointKind.Write);

        configure(
            routes.MapPost(LlmRoutes.ModelSync, (HttpContext http, LlmModelSyncService service, CancellationToken cancellationToken) =>
                SyncAsync(http, service, null, cancellationToken)).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSessionExceptEmergencyLink(),
            KcEndpointKind.Write);

        configure(
            routes.MapPost(LlmRoutes.ProviderModelSync, (string providerId, HttpContext http, LlmModelSyncService service, CancellationToken cancellationToken) =>
                SyncAsync(http, service, providerId, cancellationToken)).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSessionExceptEmergencyLink(),
            KcEndpointKind.Write);

        configure(routes.MapGet(LlmRoutes.ModelSyncLog, ListSyncLogAsync).AllowRecoveryRestrictedSession(), KcEndpointKind.Read);

        configure(
            routes.MapPut(LlmRoutes.ModelEnabled, SetModelEnabledAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxProviderBodyBytes)),
            KcEndpointKind.Destructive);

        configure(routes.MapDelete(LlmRoutes.Model, DeleteModelAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary), KcEndpointKind.Destructive);

        configure(routes.MapPut(LlmRoutes.ModelDefault, SetDefaultModelAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary), KcEndpointKind.Destructive);

        configure(
            routes.MapGet(LlmRoutes.Tasks, (LlmTaskModelService service, CancellationToken cancellationToken) =>
                service.ListAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(LlmRoutes.Task, SetTaskModelAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(LlmFieldLimits.MaxTaskBodyBytes)),
            KcEndpointKind.Destructive);

        return routes;
    }

    private static void Locked(RouteHandlerBuilder endpoint, KcEndpointKind kind, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure(endpoint, kind);
        endpoint.AddEndpointFilter<ProviderSettingsLockFilter>();
    }

    private static async Task<IResult> CreateProviderAsync(
        HttpRequest request,
        LlmProviderService service,
        ILlmProviderChangeAudit audit,
        IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<LlmProviderCreateInput>(request, LlmFieldLimits.MaxProviderBodyBytes, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var outcome = await service.CreateAsync(input, cancellationToken);
        if (outcome.EndpointChanged)
        {
            await audit.EndpointChangedAsync(input.ProviderId, request.HttpContext, cancellationToken);
        }

        return outcome.Result switch
        {
            CreateLlmProviderResult.Created => Results.NoContent(),
            CreateLlmProviderResult.DuplicateProviderId => Status(StatusCodes.Status409Conflict),
            CreateLlmProviderResult.ManagedElsewhere => ManagedElsewhere(),
            CreateLlmProviderResult.InvalidProviderName =>
                JsonRequestBody.Refused(nameof(LlmProviderCreateInput.ProviderName), LlmErrorTexts.NameEmptyAfterCleaning),
            _ => JsonRequestBody.Refused(nameof(LlmProviderCreateInput.BaseUrl), LlmErrorTexts.EndpointNotAllowed),
        };
    }

    private static async Task<IResult> DiscoverProvidersAsync(
        HttpRequest request, LlmProviderDiscoveryService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var webSearch = false;
        if (request.ContentLength is > 0 || (request.ContentLength is null && request.HasJsonContentType()))
        {
            var (input, refusal) = await ReadAsync<DiscoverLlmProvidersInput>(request, LlmFieldLimits.MaxProviderBodyBytes, json, cancellationToken);
            if (input is null)
            {
                return refusal!;
            }

            webSearch = input.WebSearch;
        }

        var discovery = await service.DiscoverAsync(webSearch, cancellationToken);
        return discovery is null ? Status(StatusCodes.Status409Conflict) : Results.Ok(discovery);
    }

    private static async Task<IResult> UpdateProviderAsync(
        string providerId,
        HttpRequest request,
        LlmProviderService service,
        ILlmProviderChangeAudit audit,
        IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<LlmProviderUpdateInput>(request, LlmFieldLimits.MaxProviderBodyBytes, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (KcOwnPage.IsElsewhere(request.HttpContext) && await service.DropsKeyAsync(providerId, input, cancellationToken))
        {
            return KcOwnPage.Refused(request.HttpContext);
        }

        if (AsksOwnProofPerChange(options.Value)
            && await service.ChangesMoreThanNameOrderAndOffAsync(providerId, input, cancellationToken)
            && await KcFreshSignIn.RefusalAsync(request.HttpContext) is { } unasked)
        {
            return unasked;
        }

        var redirects = (options.Value.Auth.Enabled || KcOwnPage.IsElsewhere(request.HttpContext))
            && await service.ChangesDestinationAsync(providerId, input, cancellationToken);
        if (redirects && await KcFreshSignIn.RefusalAsync(request.HttpContext) is { } stale)
        {
            return stale;
        }

        var switchesOnInternet = !redirects && await KcFreshSignIn.AsksAsync(request.HttpContext)
            && await service.SwitchesOnInternetAsync(providerId, input, cancellationToken);
        if (switchesOnInternet && await KcFreshSignIn.RefusalAsync(request.HttpContext) is { } unproven)
        {
            return unproven;
        }

        return await LlmOutgoingProof.ChangeAsync(
            request.HttpContext,
            check => check.OfProviderChangeAsync(providerId, input, cancellationToken),
            () => StoreProviderChangeAsync(
                providerId, input, AsksOwnProofPerChange(options.Value), request.HttpContext, service, audit, cancellationToken));
    }

    private static async Task<IResult> StoreProviderChangeAsync(
        string providerId,
        LlmProviderUpdateInput input,
        bool asksOwnProof,
        HttpContext http,
        LlmProviderService service,
        ILlmProviderChangeAudit audit,
        CancellationToken cancellationToken)
    {
        var switches = await service.SwitchesOnAsync(providerId, input, cancellationToken);
        // Asked again inside the gate: a request checked while the provider was on must not switch it on after another switched it off.
        if (switches && asksOwnProof && !KcFreshSignIn.IsProven(http))
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: LlmErrorTexts.ProviderChangedTitle);
        }

        var before = await service.ShownStateAsync(providerId, cancellationToken);
        var outcome = await service.UpdateAsync(providerId, input, cancellationToken);
        if (outcome.Result == UpdateLlmProviderResult.Updated
            && before != await service.ShownStateAsync(providerId, cancellationToken))
        {
            await LlmUnprovenChangeLog.RecordAsync(http);
        }

        if (outcome.EndpointChanged)
        {
            await audit.EndpointChangedAsync(providerId, http, cancellationToken);
        }

        return outcome.Result switch
        {
            UpdateLlmProviderResult.Updated => Results.NoContent(),
            UpdateLlmProviderResult.UnknownProvider => Status(StatusCodes.Status404NotFound),
            UpdateLlmProviderResult.ManagedElsewhere => ManagedElsewhere(),
            UpdateLlmProviderResult.Conflict =>
                Results.Problem(statusCode: StatusCodes.Status409Conflict, title: LlmErrorTexts.ProviderChangedTitle),
            UpdateLlmProviderResult.InvalidProviderName =>
                JsonRequestBody.Refused(nameof(LlmProviderUpdateInput.ProviderName), LlmErrorTexts.NameEmptyAfterCleaning),
            _ => JsonRequestBody.Refused(nameof(LlmProviderUpdateInput.BaseUrl), LlmErrorTexts.EndpointNotAllowed),
        };
    }

    // Where every action takes its own proof, removing a provider or its key is such an action.
    private static bool AsksOwnProofPerChange(CogiArtCommonOptions options) => options.Auth is { Enabled: true, OwnProofPerAction: true };

    private static async Task<IResult> DeleteProviderAsync(
        string providerId, HttpContext http, LlmProviderService service, IOptions<CogiArtCommonOptions> options, CancellationToken cancellationToken)
    {
        if (AsksOwnProofPerChange(options.Value) && await KcFreshSignIn.RefusalAsync(http) is { } unasked)
        {
            return unasked;
        }

        return await LlmOutgoingProof.ChangeAsync(
            http,
            check => check.OfProviderRemovalAsync(providerId, cancellationToken),
            async () => await service.DeleteAsync(providerId, cancellationToken) switch
            {
                DeleteLlmProviderResult.Deleted => Results.NoContent(),
                DeleteLlmProviderResult.UnknownProvider => Status(StatusCodes.Status404NotFound),
                DeleteLlmProviderResult.ManagedElsewhere => ManagedElsewhere(),
                _ => Status(StatusCodes.Status409Conflict),
            });
    }

    private static async Task<IResult> AddModelAsync(
        HttpRequest request, LlmModelService service, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (AsksOwnProofPerChange(options.Value) && await KcFreshSignIn.RefusalAsync(request.HttpContext) is { } unasked)
        {
            return unasked;
        }

        var (input, refusal) = await ReadAsync<LlmModelInput>(request, LlmFieldLimits.MaxProviderBodyBytes, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        return await service.AddAsync(input, cancellationToken) switch
        {
            AddLlmModelResult.Added => Results.NoContent(),
            AddLlmModelResult.UnknownProvider => Status(StatusCodes.Status404NotFound),
            AddLlmModelResult.ManagedElsewhere => ManagedElsewhere(),
            _ => Status(StatusCodes.Status409Conflict),
        };
    }

    private static async Task<IResult> SyncAsync(
        HttpContext http, LlmModelSyncService service, string? providerId, CancellationToken cancellationToken)
    {
        if (await LlmOutgoingProof.RefusalAsync(http, check => check.OfModelUpdateAsync(providerId, cancellationToken)) is { } unproven)
        {
            return unproven;
        }

        var result = await service.SyncAsync(providerId, cancellationToken);
        return result is null ? Status(StatusCodes.Status409Conflict) : Results.Ok(result);
    }

    private static async Task<IResult> ListSyncLogAsync(HttpRequest request, LlmModelSyncService service, CancellationToken cancellationToken)
    {
        var limit = LlmModelSyncLimits.DefaultLogLimit;
        if (request.Query.TryGetValue(LlmRoutes.LimitQueryKey, out var asked)
            && (!int.TryParse(asked.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out limit)
                || limit < LlmModelSyncLimits.MinLogLimit
                || limit > LlmModelSyncLimits.MaxLogLimit))
        {
            return JsonRequestBody.Refused(LlmErrorTexts.LimitKey, LlmErrorTexts.LimitOutOfRange);
        }

        return Results.Ok(await service.ListLogAsync(limit, cancellationToken));
    }

    private static async Task<IResult> SetModelEnabledAsync(
        string modelId, HttpRequest request, LlmModelService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        modelId = await service.IdentifierOfAsync(modelId, cancellationToken);
        var (input, refusal) = await ReadAsync<LlmModelEnabledInput>(request, LlmFieldLimits.MaxProviderBodyBytes, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var isEnabled = input.IsEnabled!.Value;
        return await LlmOutgoingProof.ChangeAsync(
            request.HttpContext,
            check => check.OfModelSwitchAsync(modelId, isEnabled, cancellationToken),
            async () =>
            {
                var result = await service.SetEnabledAsync(modelId, isEnabled, cancellationToken);
                if (result == SetLlmModelEnabledResult.Done)
                {
                    await LlmUnprovenChangeLog.RecordAsync(request.HttpContext);
                }

                return result switch
                {
                    SetLlmModelEnabledResult.Done => Results.NoContent(),
                    SetLlmModelEnabledResult.UnknownModel => Status(StatusCodes.Status404NotFound),
                    SetLlmModelEnabledResult.ManagedElsewhere => ManagedElsewhere(),
                    _ => Status(StatusCodes.Status409Conflict),
                };
            });
    }

    private static async Task<IResult> DeleteModelAsync(
        string modelId, HttpContext http, LlmModelService service, IOptions<CogiArtCommonOptions> options, CancellationToken cancellationToken)
    {
        modelId = await service.IdentifierOfAsync(modelId, cancellationToken);
        if (AsksOwnProofPerChange(options.Value) && await KcFreshSignIn.RefusalAsync(http) is { } unasked)
        {
            return unasked;
        }

        return await LlmOutgoingProof.ChangeAsync(
            http,
            check => check.OfModelRemovalAsync(modelId, cancellationToken),
            async () => await service.DeleteAsync(modelId, cancellationToken) switch
            {
                DeleteLlmModelResult.Deleted => Results.NoContent(),
                DeleteLlmModelResult.UnknownModel => Status(StatusCodes.Status404NotFound),
                DeleteLlmModelResult.ManagedElsewhere => ManagedElsewhere(),
                _ => Status(StatusCodes.Status409Conflict),
            });
    }

    private static async Task<IResult> SetDefaultModelAsync(
        string modelId, HttpContext http, LlmModelService service, CancellationToken cancellationToken)
    {
        modelId = await service.IdentifierOfAsync(modelId, cancellationToken);
        return await LlmOutgoingProof.ChangeAsync(
            http,
            check => check.OfDefaultAsync(modelId, cancellationToken),
            async () =>
            {
                var result = await service.SetDefaultAsync(modelId, cancellationToken);
                if (result == SetDefaultLlmModelResult.Done)
                {
                    await LlmUnprovenChangeLog.RecordAsync(http);
                }

                return result switch
                {
                    SetDefaultLlmModelResult.Done => Results.NoContent(),
                    SetDefaultLlmModelResult.UnknownModel => Status(StatusCodes.Status404NotFound),
                    SetDefaultLlmModelResult.ManagedElsewhere => ManagedElsewhere(),
                    _ => Status(StatusCodes.Status409Conflict),
                };
            });
    }

    private static async Task<IResult> SetTaskModelAsync(
        string taskKey, HttpRequest request, LlmTaskModelService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<LlmTaskModelInput>(request, LlmFieldLimits.MaxTaskBodyBytes, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        return await LlmOutgoingProof.ChangeAsync(
            request.HttpContext,
            check => check.OfTaskAsync(taskKey, input.ModelId, cancellationToken),
            async () =>
            {
                var result = await service.SetAsync(taskKey, input.ModelId, cancellationToken);
                if (result == SetLlmTaskModelResult.Done)
                {
                    await LlmUnprovenChangeLog.RecordAsync(request.HttpContext);
                }

                return result switch
                {
                    SetLlmTaskModelResult.Done => Results.NoContent(),
                    SetLlmTaskModelResult.ModelNotUsable => Status(StatusCodes.Status409Conflict),
                    _ => Status(StatusCodes.Status404NotFound),
                };
            });
    }

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, int maxBytes, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, maxBytes, json.Value.SerializerOptions, LlmErrorTexts.BodyKey, LlmErrorTexts.BodyNotValid, cancellationToken);

    private static IResult Status(int statusCode) => Results.Problem(statusCode: statusCode);

    private static IResult ManagedElsewhere() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: LlmErrorTexts.ManagedElsewhereTitle);
}
