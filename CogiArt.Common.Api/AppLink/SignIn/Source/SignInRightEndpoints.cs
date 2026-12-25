// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Maps the owner's routes of the sign-in right of one connected app (<see cref="SignInRoutes.Right"/>): read it, give it (PUT, needs
/// a fresh sign-in) and take it away (DELETE, without one). All need an unrestricted owner session to change anything. With the
/// library's own sessions the right is given only while the session holds: 401 when it ended meanwhile, 409 with a <c>code</c> when
/// only the owner's sign-in changed; an app with sessions of its own closes that window itself.
/// </summary>
public static class SignInRightEndpoints
{
    /// <param name="endpoints">The app's route builder</param>
    /// <param name="ownerScheme">The app's sign-in scheme of the owner; the routes accept only it</param>
    /// <param name="freshSignIn">How giving the right demands a fresh sign-in</param>
    /// <param name="configure">Attaches the app's own rules by <see cref="KcEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonSignInRight(
        this IEndpointRouteBuilder endpoints, string ownerScheme, KcAppLinkFreshSignIn freshSignIn,
        Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.SourceEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.SourceNotEnabledMessage);
        }

        AppLinkOwnerRoutes.Require(endpoints, options, ownerScheme, freshSignIn);
        Owner(
            endpoints.MapGet(SignInRoutes.Right, FindAsync).AllowRecoveryRestrictedSession(), ownerScheme, KcEndpointKind.Read,
            configure);
        var librarySessions = OwnerSessionHold.AppliesTo(options.Auth, ownerScheme);
        var give = endpoints.MapPut(
            SignInRoutes.Right,
            (HttpContext http, Guid clientId, SignInRightService service, CancellationToken cancellationToken) =>
                GiveAsync(http, service, clientId, librarySessions, cancellationToken));
        Owner(give, ownerScheme, KcEndpointKind.SecretWrite, configure);
        AppLinkOwnerRoutes.DemandFreshSignIn(give, freshSignIn);
        Owner(
            endpoints.MapDelete(SignInRoutes.Right, (Guid clientId, SignInRightService service, CancellationToken cancellationToken) =>
                SetAsync(service, clientId, false, cancellationToken)).WithWriteKind(KcWriteKind.Ordinary),
            ownerScheme, KcEndpointKind.Destructive, configure);
        return endpoints;
    }

    /// <summary>Pins a route to the owner's scheme and refuses a restricted session, unless the route allows it.</summary>
    internal static void Owner(
        RouteHandlerBuilder builder, string ownerScheme, KcEndpointKind kind, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        builder.WithMetadata(KcOwnerEndpointMetadata.Instance);
        AppLinkOwnerRoutes.Pin(builder, ownerScheme);
        builder.RequireUnrestrictedOwnerSession();
        builder.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
            return await next(context);
        });
        configure(builder, kind);
    }

    private static async Task<IResult> FindAsync(Guid clientId, SignInRightService service, CancellationToken cancellationToken) =>
        await service.FindAsync(clientId, cancellationToken) is { } answer ? Results.Ok(answer) : Results.NotFound();

    private static async Task<IResult> GiveAsync(
        HttpContext http, SignInRightService service, Guid clientId, bool librarySessions, CancellationToken cancellationToken)
    {
        if (!librarySessions)
        {
            return await SetAsync(service, clientId, true, cancellationToken);
        }

        if (await OwnerSessionHold.ReadAsync(http, cancellationToken) is not { } session)
        {
            return Results.Unauthorized();
        }

        return await session.StoreResultAsync(() => SetAsync(service, clientId, true, cancellationToken))
            ?? await session.ChangedAsync(cancellationToken);
    }

    private static async Task<IResult> SetAsync(
        SignInRightService service, Guid clientId, bool allowed, CancellationToken cancellationToken) =>
        await service.SetAsync(clientId, allowed, cancellationToken) ? Results.NoContent() : Results.NotFound();
}
