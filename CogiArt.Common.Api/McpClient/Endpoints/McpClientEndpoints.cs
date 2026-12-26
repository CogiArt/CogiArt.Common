// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// Maps the owner's routes of the McpClient area (<see cref="McpClientRoutes"/>), pinned to the Auth area's cookie scheme with the
/// recovery gate first: a session opened with a recovery code may read the settings, connections, tools and audit but change nothing;
/// adding a connection, changing its address, replacing its token and switching a tool on (Confirm or Allowed, not Off) also need a
/// fresh sign-in. A new connection, address or token is stored only while the session holds: 401 when it ended meanwhile, 409 with a
/// <c>code</c> when only the owner's sign-in changed. Bodies are at most
/// <see cref="McpClientFieldLimits.MaxBodyBytes"/>; every answer carries <c>Cache-Control: no-store</c>; the app's callback gets each
/// route with its <see cref="KcAuthEndpointKind"/> (its CSRF filter goes there). Adding a connection lists its tools at once (they
/// arrive New and Off); the connection is saved also when that check fails, its status says why. Mapping needs the area switched on,
/// else it stops with <see cref="KcMcpClientOptions.AreaNotEnabledMessage"/>.
/// </summary>
public static class McpClientEndpoints
{
    internal const int MaxAuditPageSize = 100;
    internal const int MaxAuditPage = 100_000;

    /// <param name="endpoints">The app's route builder</param>
    /// <param name="configure">Attaches the app's own conventions by <see cref="KcAuthEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonMcpClient(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure = null)
    {
        var common = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!common.McpClient.Enabled)
        {
            throw new InvalidOperationException(KcMcpClientOptions.AreaNotEnabledMessage);
        }

        var scheme = common.Auth.SchemeName;
        Read(endpoints.MapGet(McpClientRoutes.Settings, Settings), scheme, configure);
        Read(endpoints.MapGet(McpClientRoutes.Connections, (McpClientConnectionService service, CancellationToken cancellationToken) =>
            service.ListAsync(cancellationToken)), scheme, configure);
        Read(endpoints.MapGet(McpClientRoutes.Tools, ToolsAsync), scheme, configure);
        Read(endpoints.MapGet(McpClientRoutes.Audit, AuditAsync), scheme, configure);
        Write(endpoints.MapPost(McpClientRoutes.Connections, AddAsync), scheme, configure).RequireFreshOwnerSignIn().AllowPasskeyProof();
        Write(endpoints.MapPut(McpClientRoutes.Connection, UpdateAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, configure).AllowPasskeyProof();
        Write(endpoints.MapPut(McpClientRoutes.Endpoint, ChangeEndpointAsync), scheme, configure).RequireFreshOwnerSignIn().AllowPasskeyProof();
        Write(endpoints.MapPut(McpClientRoutes.Token, ReplaceTokenAsync), scheme, configure).RequireFreshOwnerSignIn().AllowPasskeyProof();
        Write(endpoints.MapDelete(McpClientRoutes.Connection, DeleteAsync).RequireOwnPage(), scheme, configure);
        Write(endpoints.MapPost(McpClientRoutes.Test, TestAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, configure);
        Write(endpoints.MapPost(McpClientRoutes.Refresh, RefreshAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, configure);
        Write(endpoints.MapPut(McpClientRoutes.Policy, SetPolicyAsync).WithWriteKind(KcWriteKind.Ordinary), scheme, configure).AllowPasskeyProof();
        return endpoints;
    }

    private static RouteHandlerBuilder Read(
        RouteHandlerBuilder builder, string scheme, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure) =>
        AuthEndpoints.Owner(builder, scheme, KcAuthEndpointKind.OwnerRead, configure).AllowRecoveryRestrictedSession();

    private static RouteHandlerBuilder Write(
        RouteHandlerBuilder builder, string scheme, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure) =>
        AuthEndpoints.Owner(builder, scheme, KcAuthEndpointKind.OwnerWrite, configure);

    private static McpClientSettingsSummary Settings(IOptions<CogiArtCommonOptions> options)
    {
        var settings = options.Value.McpClient;
        return new McpClientSettingsSummary(
            settings.AllowedHttpsHosts, settings.CallDeadlineSeconds, settings.MaxResponseBytes, settings.MaxToolCallsPerRun,
            settings.MaxConcurrentCalls, settings.MaxConnections, !options.Value.Hosting.IsServer);
    }

    private static async Task<IResult> ToolsAsync(Guid connectionId, McpClientToolService tools, CancellationToken cancellationToken) =>
        await tools.ToolsAsync(connectionId, cancellationToken) is { } list ? Results.Ok(list) : Results.NotFound();

    private static async Task<IResult> AuditAsync(
        int? page, int? pageSize, Guid? connectionId, IMcpClientRepository repository, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        var number = page ?? 1;
        var size = pageSize ?? MaxAuditPageSize;
        if (number < 1 || number > MaxAuditPage || size < 1 || size > MaxAuditPageSize)
        {
            return JsonRequestBody.Refused(McpClientEndpointTexts.PageKey, McpClientEndpointTexts.PageNotValid);
        }

        var rows = await repository.AuditAsync(owner.Value, connectionId, number, size, cancellationToken);
        var total = await repository.CountAuditAsync(owner.Value, connectionId, cancellationToken);
        return Results.Ok(new McpClientAuditPage(rows.Select(McpClientAuditEntry.Of).ToList(), total));
    }

    private static async Task<IResult> AddAsync(
        HttpContext http, McpClientConnectionService connections, McpClientToolService tools, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        // Read first, here and below: whatever changes from here on is found when the connection is stored.
        if (await OwnerSessionHold.ReadAsync(http, cancellationToken) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<McpClientConnectionInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var result = await session.StoreResultAsync(
            () => connections.AddAsync(input!.Key, input.Name, input.BaseUrl, input.Token, input.ReachesOutside));
        if (result is null)
        {
            return await session.ChangedAsync(cancellationToken);
        }

        if (result.Outcome != McpClientConnectionOutcome.Saved)
        {
            return Refusal(result.Outcome);
        }

        await tools.RefreshAsync(result.Connection!.Id, cancellationToken);
        var saved = (await connections.ListAsync(cancellationToken)).Single(connection => connection.Id == result.Connection.Id);
        return Results.Json(saved, json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid connectionId, HttpContext http, McpClientConnectionService connections, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<McpClientConnectionUpdateInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        // Saying that a connection stays inside switches a protection off, like switching a tool on.
        if (input!.ReachesOutside == false && await connections.ReachesOutsideAsync(connectionId, cancellationToken)
            && await KcFreshSignIn.RefusalAsync(http) is { } stale)
        {
            return stale;
        }

        if (await KcFreshSignIn.AsksAtHouseAsync(http)
            && await connections.SwitchesOnOutwardAsync(
                connectionId, input.Enabled, KcOwnPage.IsElsewhere(http) ? true : input.ReachesOutside, cancellationToken)
            && await KcFreshSignIn.RefusalAsync(http) is { } unproven)
        {
            return unproven;
        }

        return Answer((await connections.UpdateAsync(connectionId, input.Name, input.Enabled, input.ReachesOutside)).Outcome);
    }

    private static async Task<IResult> ChangeEndpointAsync(
        Guid connectionId, HttpContext http, McpClientConnectionService connections, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (await OwnerSessionHold.ReadAsync(http, cancellationToken) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<McpClientEndpointInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var result = await session.StoreResultAsync(() => connections.ChangeEndpointAsync(connectionId, input!.BaseUrl, input.Token));
        return result is null ? await session.ChangedAsync(cancellationToken) : Answer(result.Outcome);
    }

    private static async Task<IResult> ReplaceTokenAsync(
        Guid connectionId, HttpContext http, McpClientConnectionService connections, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (await OwnerSessionHold.ReadAsync(http, cancellationToken) is not { } session)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await ReadAsync<McpClientTokenInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var result = await session.StoreResultAsync(() => connections.ReplaceTokenAsync(connectionId, input!.Token));
        return result is null ? await session.ChangedAsync(cancellationToken) : Answer(result.Outcome);
    }

    private static async Task<IResult> DeleteAsync(Guid connectionId, McpClientConnectionService connections) =>
        await connections.DeleteAsync(connectionId) ? Results.NoContent() : Results.NotFound();

    private static async Task<IResult> TestAsync(Guid connectionId, McpClientToolService tools, CancellationToken cancellationToken) =>
        await tools.TestAsync(connectionId, cancellationToken) is { } result ? Results.Ok(result) : Results.NotFound();

    private static async Task<IResult> RefreshAsync(Guid connectionId, McpClientToolService tools, CancellationToken cancellationToken) =>
        await tools.RefreshAsync(connectionId, cancellationToken) is { } result ? Results.Ok(result) : Results.NotFound();

    private static async Task<IResult> SetPolicyAsync(
        Guid toolId, HttpContext http, McpClientToolService tools, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadAsync<McpClientPolicyInput>(http.Request, json, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        if (input!.Policy != McpClientToolPolicy.Off && await KcFreshSignIn.RefusalAsync(http) is { } stale)
        {
            return stale;
        }

        return await tools.SetPolicyAsync(toolId, input.Policy, input.Fingerprint) switch
        {
            McpClientPolicyOutcome.Saved => Results.NoContent(),
            McpClientPolicyOutcome.ToolChangedMeanwhile =>
                Results.Problem(statusCode: StatusCodes.Status409Conflict, title: McpClientEndpointTexts.ToolChangedMeanwhile),
            McpClientPolicyOutcome.PolicyNotAllowed => JsonRequestBody.Refused(McpClientEndpointTexts.PolicyKey, McpClientEndpointTexts.PolicyNotAllowed),
            McpClientPolicyOutcome.ToolNotAcceptable => JsonRequestBody.Refused(McpClientEndpointTexts.PolicyKey, McpClientEndpointTexts.ToolNotAcceptable),
            _ => Results.NotFound(),
        };
    }

    private static IResult Answer(McpClientConnectionOutcome outcome) =>
        outcome == McpClientConnectionOutcome.Saved ? Results.NoContent() : Refusal(outcome);

    internal static IResult Refusal(McpClientConnectionOutcome outcome) => outcome switch
    {
        McpClientConnectionOutcome.NotFound => Results.NotFound(),
        McpClientConnectionOutcome.TooManyConnections =>
            Results.Problem(statusCode: StatusCodes.Status409Conflict, title: McpClientEndpointTexts.TooManyConnections),
        McpClientConnectionOutcome.InvalidKey => JsonRequestBody.Refused(McpClientEndpointTexts.KeyKey, McpClientEndpointTexts.KeyNotValid),
        McpClientConnectionOutcome.KeyTaken => JsonRequestBody.Refused(McpClientEndpointTexts.KeyKey, McpClientEndpointTexts.KeyTaken),
        McpClientConnectionOutcome.InvalidName => JsonRequestBody.Refused(McpClientEndpointTexts.NameKey, McpClientEndpointTexts.NameNotValid),
        McpClientConnectionOutcome.InvalidBaseUrl => JsonRequestBody.Refused(McpClientEndpointTexts.BaseUrlKey, McpClientEndpointTexts.BaseUrlNotValid),
        McpClientConnectionOutcome.BaseUrlNotLoopback =>
            JsonRequestBody.Refused(McpClientEndpointTexts.BaseUrlKey, McpClientEndpointTexts.BaseUrlNotLoopback),
        McpClientConnectionOutcome.HostNotAllowed => JsonRequestBody.Refused(McpClientEndpointTexts.BaseUrlKey, McpClientEndpointTexts.HostNotAllowed),
        McpClientConnectionOutcome.HttpNotOnServer => JsonRequestBody.Refused(McpClientEndpointTexts.BaseUrlKey, McpClientEndpointTexts.HttpNotOnServer),
        McpClientConnectionOutcome.BaseUrlIsSelf => JsonRequestBody.Refused(McpClientEndpointTexts.BaseUrlKey, McpClientEndpointTexts.BaseUrlIsSelf),
        McpClientConnectionOutcome.InvalidTokenExpiry =>
            JsonRequestBody.Refused(McpClientEndpointTexts.TokenExpiresUtcKey, McpClientEndpointTexts.TokenExpiresUtcNotValid),
        _ => JsonRequestBody.Refused(McpClientEndpointTexts.TokenKey, McpClientEndpointTexts.TokenNotValid),
    };

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, McpClientFieldLimits.MaxBodyBytes, json.Value.SerializerOptions, McpClientEndpointTexts.BodyKey,
            McpClientEndpointTexts.BodyNotValid, cancellationToken);
}
