// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using System.Globalization;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Devices.Auth;
using CogiArt.Common.Api.Devices.Service;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// Maps the Devices area (<see cref="DevicesRoutes"/>). The owner's routes are pinned to the Auth area's cookie scheme and carry the
/// recovery gate: a session opened with a recovery code may read the settings, the list, the code state and the audit, but not create or
/// cancel a code, rename or revoke a device; a new code also needs a fresh sign-in (<see cref="KcFreshSignIn"/>). The pairing call is
/// anonymous, behind the Auth area's flood limit, and never answers 401: 201 with the token (the only time it leaves the server), 400
/// for a malformed body or name, 403 titled <see cref="DevicesEndpointTexts.CodeInvalid"/> for every failure of the code and
/// <see cref="DevicesEndpointTexts.OriginRefused"/> for a refused browser origin, 409 titled <see cref="DevicesEndpointTexts.TooManyDevices"/>,
/// 429 with <c>Retry-After</c> from the address brake. The self route answers the calling device and lets it end itself. Every answer
/// carries <c>Cache-Control: no-store</c>; the app's callback gets each route with its <see cref="KcAuthEndpointKind"/>. Mapping needs the
/// area switched on, else it stops with <see cref="KcDevicesOptions.AreaNotEnabledMessage"/>.
/// </summary>
public static class DevicesEndpoints
{
    private const string OriginFormat = "{0}://{1}";

    /// <param name="endpoints">The app's route builder</param>
    /// <param name="configure">Attaches the app's own conventions by <see cref="KcAuthEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonDevices(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure = null)
    {
        var common = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!common.Devices.Enabled)
        {
            throw new InvalidOperationException(KcDevicesOptions.AreaNotEnabledMessage);
        }

        var scheme = common.Auth.SchemeName;
        var flood = endpoints.ServiceProvider.GetRequiredService<KcAuthFloodGate>();
        AuthEndpoints.Owner(endpoints.MapGet(DevicesRoutes.Settings, Settings), scheme, KcAuthEndpointKind.OwnerRead, configure)
            .AllowRecoveryRestrictedSession();
        AuthEndpoints.Owner(endpoints.MapGet(DevicesRoutes.Devices, (DeviceService service, CancellationToken cancellationToken) =>
            service.ListAsync(cancellationToken)), scheme, KcAuthEndpointKind.OwnerRead, configure).AllowRecoveryRestrictedSession();
        AuthEndpoints.Owner(endpoints.MapGet(DevicesRoutes.Events, EventsAsync), scheme, KcAuthEndpointKind.OwnerRead, configure)
            .AllowRecoveryRestrictedSession();
        AuthEndpoints.Owner(endpoints.MapGet(DevicesRoutes.PairingCode, (DeviceService service) => service.CodeStatus()),
            scheme, KcAuthEndpointKind.OwnerRead, configure).AllowRecoveryRestrictedSession();
        AuthEndpoints.Owner(endpoints.MapPost(DevicesRoutes.PairingCode, CreateCodeAsync), scheme, KcAuthEndpointKind.OwnerWrite, configure)
            .RequireFreshOwnerSignIn()
            .AllowPasskeyProof();
        AuthEndpoints.Owner(endpoints.MapDelete(DevicesRoutes.PairingCode, CancelCodeAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, KcAuthEndpointKind.OwnerWrite, configure);
        AuthEndpoints.Owner(endpoints.MapPut(DevicesRoutes.Device, RenameAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, KcAuthEndpointKind.OwnerWrite, configure);
        AuthEndpoints.Owner(endpoints.MapDelete(DevicesRoutes.Device, RevokeAsync).RequireOwnPage(), scheme, KcAuthEndpointKind.OwnerWrite, configure);
        AuthEndpoints.Anonymous(endpoints.MapPost(DevicesRoutes.Pair, PairAsync).WithWriteKind(KcWriteKind.Program), KcAuthEndpointKind.AnonymousWrite, configure, flood);
        Device(endpoints.MapGet(DevicesRoutes.Self, Self));
        Device(endpoints.MapDelete(DevicesRoutes.Self, RevokeSelfAsync).WithWriteKind(KcWriteKind.Program));
        return endpoints;
    }

    private static void Device(RouteHandlerBuilder builder) =>
        builder.RequireAnyDevice().AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = DevicesEndpointTexts.NoStore;
            return await next(context);
        });

    private static DevicesSettingsSummary Settings(HttpRequest request, IOptions<CogiArtCommonOptions> options)
    {
        var devices = options.Value.Devices;
        return new DevicesSettingsSummary(
            ServerOrigin(request, options.Value), devices.LinkScheme, devices.Scopes, devices.DefaultScope, devices.PairingCodeLifetimeMinutes,
            devices.MaxActiveDevices, devices.IdleExpiryDays);
    }

    private static Task<IReadOnlyList<DeviceEventSummary>> EventsAsync(
        int? page, int? pageSize, DeviceService service, CancellationToken cancellationToken) =>
        service.ListEventsAsync(page ?? 1, pageSize ?? DeviceService.MaxEventPageSize, cancellationToken);

    private static async Task<IResult> CreateCodeAsync(
        HttpContext http, DeviceService service, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(http) is not { } session)
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        var (input, refusal) = await ReadAsync<DeviceCodeInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var result = await service.CreateCodeAsync(
            session.Id, input!.Label, input.Scope, ServerOrigin(http.Request, options.Value), SignInDeviceReader.Read(http).Ip, cancellationToken);
        return result.Outcome switch
        {
            DeviceCodeOutcome.Created => Results.Json(result.Created, json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created),
            DeviceCodeOutcome.InvalidLabel => JsonRequestBody.Refused(DevicesEndpointTexts.LabelKey, DevicesEndpointTexts.LabelNotValid),
            DeviceCodeOutcome.InvalidScope => JsonRequestBody.Refused(DevicesEndpointTexts.ScopeKey, DevicesEndpointTexts.ScopeNotValid),
            _ => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: DevicesEndpointTexts.TooManyDevices),
        };
    }

    private static async Task<IResult> CancelCodeAsync(HttpContext http, DeviceService service)
    {
        await service.CancelCodeAsync(SignInDeviceReader.Read(http).Ip);
        return Results.NoContent();
    }

    private static async Task<IResult> RenameAsync(
        Guid deviceId, HttpContext http, DeviceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<DeviceLabelInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        return await service.RenameAsync(deviceId, input!.Label, SignInDeviceReader.Read(http).Ip) switch
        {
            DeviceRenameOutcome.Renamed => Results.NoContent(),
            DeviceRenameOutcome.InvalidLabel => JsonRequestBody.Refused(DevicesEndpointTexts.LabelKey, DevicesEndpointTexts.LabelNotValid),
            _ => Results.NotFound(),
        };
    }

    private static async Task<IResult> RevokeAsync(Guid deviceId, HttpContext http, DeviceService service) =>
        await service.RevokeAsync(deviceId, SignInDeviceReader.Read(http).Ip) ? Results.NoContent() : Results.NotFound();

    private static async Task<IResult> PairAsync(
        HttpContext http, DevicePairingService service, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<DevicePairRequest>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var origin = http.Request.Headers.TryGetValue(HeaderNames.Origin, out var origins) ? origins.ToString() : null;
        var client = new DeviceClient(SignInDeviceReader.Read(http).Ip, origin, ServerOrigin(http.Request, options.Value));
        var result = await service.PairAsync(input!, client);
        switch (result.Outcome)
        {
            case DevicePairOutcome.Paired:
                return Results.Json(result.Paired, json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created);
            case DevicePairOutcome.InvalidName:
                return JsonRequestBody.Refused(DevicesEndpointTexts.NameKey, DevicesEndpointTexts.NameNotValid);
            case DevicePairOutcome.OriginRefused:
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: DevicesEndpointTexts.OriginRefused);
            case DevicePairOutcome.TooManyDevices:
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: DevicesEndpointTexts.TooManyDevices);
            case DevicePairOutcome.AddressUnknown:
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: DevicesEndpointTexts.AddressUnknown);
            case DevicePairOutcome.Throttled:
                var seconds = (int)Math.Ceiling(result.RetryAfter!.Value.TotalSeconds);
                http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            default:
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: DevicesEndpointTexts.CodeInvalid);
        }
    }

    private static IResult Self(HttpContext http) =>
        KcDeviceCallerReader.Read(http.User) is { } caller
            ? Results.Ok(new DeviceSelfSummary(caller.DeviceId, caller.OwnerId, caller.Scope))
            : Results.StatusCode(StatusCodes.Status401Unauthorized);

    private static async Task<IResult> RevokeSelfAsync(HttpContext http, DeviceService service)
    {
        if (KcDeviceCallerReader.Read(http.User) is not { } caller)
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        await service.RevokeSelfAsync(caller.DeviceId, caller.OwnerId, SignInDeviceReader.Read(http).Ip);
        return Results.NoContent();
    }

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, DevicesFieldLimits.MaxBodyBytes, json.Value.SerializerOptions, DevicesEndpointTexts.BodyKey,
            DevicesEndpointTexts.BodyNotValid, cancellationToken);

    private static string ServerOrigin(HttpRequest request, CogiArtCommonOptions options) =>
        options.Hosting.IsServer && options.Hosting.NormalizedPublicOrigin is { } publicOrigin
            ? publicOrigin
            : string.Format(CultureInfo.InvariantCulture, OriginFormat, request.Scheme, request.Host.Value);
}
