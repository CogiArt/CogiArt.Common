// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// Maps the MCP area. The owner's routes (<see cref="McpRoutes"/>: settings, list, create, revoke) are pinned to the app's owner scheme
/// with <see cref="KcEndpointAuthorization.RequireScheme"/> (an MCP token never opens them; the MCP scheme itself is refused as owner
/// scheme), carry the recovery gate (<see cref="KcRecoveryRestriction"/>: a session opened with a recovery code may only read them), answer with <c>Cache-Control: no-store</c> and are handed to the app's callback by <see cref="KcEndpointKind"/> (create is
/// <see cref="KcEndpointKind.SecretWrite"/>, revoke <see cref="KcEndpointKind.Destructive"/>). Create answers 201 with the token (the only
/// time it leaves the server), 400 with the key <c>Label</c>, <c>Scope</c> or
/// <c>Confirmation</c> (a scope of <see cref="KcMcpOptions.ConfirmScopes"/> without <c>confirmed: true</c>), 409 over the active limit;
/// with the library's own sessions the token is stored only while the session holds (401 when it ended meanwhile, 409 with a
/// <c>code</c> when only the owner's sign-in changed), an app with sessions of its own closes that window itself; revoke answers 204 (also again)
/// or 404 for an unknown or invisible token. The MCP route (<see cref="KcMcpOptions.Route"/>) is the SDK's endpoint with
/// <see cref="McpEndpointMetadata"/>, the policy <see cref="KcMcpAuthentication.PolicyName"/> and the gate <see cref="McpRouteGate"/>;
/// every other method there is 405, anonymous, so an app's fallback policy cannot turn it into 401 (it answers nothing but 405). With the Auth area on and the owner scheme being its cookie scheme, creating a token needs a fresh
/// sign-in (<see cref="KcFreshSignIn"/>, unless <see cref="KcAuthOptions.FreshSignInForMcpTokens"/> is off). The app needs <c>UseAuthentication</c> and <c>UseAuthorization</c> (and, behind a proxy,
/// <c>UseForwardedHeaders</c> before them). Mapping needs the area switched on, else it stops with
/// <see cref="KcMcpOptions.AreaNotEnabledMessage"/>.
/// </summary>
public static class McpEndpoints
{
    public const string OwnerSchemeIsMcpSchemeMessage =
        "The owner's token routes must be pinned to the app's own sign-in scheme, never to the MCP token scheme.";

    private const int OtherMethodsOrder = 1;

    /// <param name="endpoints">The app's route builder</param>
    /// <param name="ownerScheme">The app's sign-in scheme of the owner (e.g. its cookie scheme); the token routes accept only it</param>
    /// <param name="configure">Attaches the app's own conventions (CSRF filter, extra policy) by <see cref="KcEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonMcp(
        this IEndpointRouteBuilder endpoints, string ownerScheme, Action<RouteHandlerBuilder, KcEndpointKind>? configure = null)
    {
        var mcp = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Mcp;
        if (!mcp.Enabled)
        {
            throw new InvalidOperationException(KcMcpOptions.AreaNotEnabledMessage);
        }

        if (string.IsNullOrWhiteSpace(ownerScheme) || string.Equals(ownerScheme, KcMcpAuthentication.SchemeName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(OwnerSchemeIsMcpSchemeMessage);
        }

        Owner(endpoints.MapGet(McpRoutes.Settings, Settings).AllowRecoveryRestrictedSession(), ownerScheme, KcEndpointKind.Read, configure);
        Owner(endpoints.MapGet(McpRoutes.Tokens, (McpTokenService service, CancellationToken cancellationToken) =>
            service.ListAsync(cancellationToken)).AllowRecoveryRestrictedSession(), ownerScheme, KcEndpointKind.Read, configure);
        var auth = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth;
        var librarySessions = OwnerSessionHold.AppliesToOrWarn(
            endpoints.ServiceProvider, auth, ownerScheme, typeof(McpEndpoints), "the MCP token routes");
        var create = endpoints.MapPost(
            McpRoutes.Tokens,
            (HttpRequest request, McpTokenService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
                CreateAsync(request, service, json, librarySessions, cancellationToken));
        Owner(create.ProvenAtHouse().AllowPasskeyProof(), ownerScheme, KcEndpointKind.SecretWrite, configure, NeedsFreshSignIn(endpoints, ownerScheme), OwnProofPerAction(endpoints));
        Owner(endpoints.MapDelete(McpRoutes.Token, RevokeAsync).RequireOwnPage(), ownerScheme, KcEndpointKind.Destructive, configure);

        endpoints.MapMcp(mcp.Route)
            .WithWriteKind(KcWriteKind.Program)
            .WithMetadata(new McpEndpointMetadata())
            .WithMetadata(new AuthorizeAttribute(KcMcpAuthentication.PolicyName) { AuthenticationSchemes = KcMcpAuthentication.SchemeName })
            .Add(builder =>
            {
                var inner = builder.RequestDelegate ?? throw new InvalidOperationException(KcMcpOptions.AreaNotEnabledMessage);
                builder.RequestDelegate = context => McpRouteGate.InvokeAsync(context, inner);
            });
        endpoints.Map(mcp.Route, McpRouteGate.RefuseOtherMethods).WithWriteKind(KcWriteKind.Program).WithOrder(OtherMethodsOrder).AllowAnonymous();
        return endpoints;
    }

    private static bool OwnProofPerAction(IEndpointRouteBuilder endpoints) =>
        endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.OwnProofPerAction;

    private static bool NeedsFreshSignIn(IEndpointRouteBuilder endpoints, string ownerScheme)
    {
        var auth = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth;
        return auth.Enabled && (auth.FreshSignInForMcpTokens || auth.OwnProofPerAction) && string.Equals(ownerScheme, auth.SchemeName, StringComparison.Ordinal);
    }

    private static void Owner(
        RouteHandlerBuilder builder, string ownerScheme, KcEndpointKind kind, Action<RouteHandlerBuilder, KcEndpointKind>? configure,
        bool freshSignIn = false, bool proofLast = false)
    {
        builder.RequireScheme(ownerScheme).RequireUnrestrictedOwnerSession();
        if (freshSignIn && !proofLast)
        {
            builder.RequireFreshOwnerSignIn();
        }

        builder.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = KcMcpAuthentication.NoStore;
            return await next(context);
        });
        configure?.Invoke(builder, kind);
        if (freshSignIn && proofLast)
        {
            // An own proof runs behind the app's own filters.
            builder.RequireFreshOwnerSignIn();
        }
    }

    private static McpSettingsSummary Settings(IOptions<CogiArtCommonOptions> options, McpTokenService service)
    {
        var mcp = options.Value.Mcp;
        return new McpSettingsSummary(
            mcp.Route, mcp.ServerName, mcp.TokenPrefix, mcp.Scopes, mcp.DefaultScope, mcp.TokenLifetimeDays, mcp.MaxActiveTokensPerOwner,
            mcp.ConfirmScopes, service.CallCountWindowDays);
    }

    private static async Task<IResult> CreateAsync(
        HttpRequest request, McpTokenService service, IOptions<JsonOptions> json, bool librarySessions, CancellationToken cancellationToken)
    {
        // Read first: whatever changes from here on is found when the token is stored.
        var session = librarySessions ? await OwnerSessionHold.ReadAsync(request.HttpContext, cancellationToken) : null;
        if (librarySessions && session is null)
        {
            return Results.Unauthorized();
        }

        var (input, refusal) = await JsonRequestBody.ReadAsync<McpTokenInput>(
            request, McpFieldLimits.MaxManagementBodyBytes, json.Value.SerializerOptions, McpEndpointTexts.BodyKey,
            McpEndpointTexts.BodyNotValid, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        Task<McpTokenCreateResult> Create() => service.CreateAsync(input!.Label, input.Scope, input.Confirmed == true, cancellationToken);
        var result = session is null ? await Create() : await session.StoreResultAsync(Create);
        if (result is null)
        {
            return await session!.ChangedAsync(cancellationToken);
        }

        return result.Outcome switch
        {
            McpTokenCreateOutcome.Created => Results.Json(result.Token, json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created),
            McpTokenCreateOutcome.InvalidLabel => JsonRequestBody.Refused(McpEndpointTexts.LabelKey, McpEndpointTexts.LabelNotValid),
            McpTokenCreateOutcome.InvalidScope => JsonRequestBody.Refused(McpEndpointTexts.ScopeKey, McpEndpointTexts.ScopeNotValid),
            McpTokenCreateOutcome.ConfirmationMissing =>
                JsonRequestBody.Refused(McpEndpointTexts.ConfirmationKey, McpEndpointTexts.ConfirmationMissing),
            _ => Results.Problem(statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<IResult> RevokeAsync(Guid tokenId, McpTokenService service, CancellationToken cancellationToken) =>
        await service.RevokeAsync(tokenId, cancellationToken) ? Results.NoContent() : Results.NotFound();
}
