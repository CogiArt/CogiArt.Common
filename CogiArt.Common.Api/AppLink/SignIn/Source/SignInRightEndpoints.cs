// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Maps the owner's routes of the sign-in right of one connected app (<see cref="SignInRoutes.Right"/>): read it, give it (PUT, needs
/// a fresh sign-in) and take it away (DELETE, without one). All need an unrestricted owner session to change anything.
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
        var give = endpoints.MapPut(SignInRoutes.Right, (Guid clientId, SignInRightService service, CancellationToken cancellationToken) =>
            SetAsync(service, clientId, true, cancellationToken));
        Owner(give, ownerScheme, KcEndpointKind.SecretWrite, configure);
        AppLinkOwnerRoutes.DemandFreshSignIn(give, freshSignIn);
        Owner(
            endpoints.MapDelete(SignInRoutes.Right, (Guid clientId, SignInRightService service, CancellationToken cancellationToken) =>
                SetAsync(service, clientId, false, cancellationToken)),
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

    private static async Task<IResult> SetAsync(
        SignInRightService service, Guid clientId, bool allowed, CancellationToken cancellationToken) =>
        await service.SetAsync(clientId, allowed, cancellationToken) ? Results.NoContent() : Results.NotFound();
}
