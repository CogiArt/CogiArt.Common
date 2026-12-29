// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// Maps the session routes (<see cref="AuthRoutes"/>). The anonymous ones (state, setup, sign-in, sign-out) read the cookie themselves;
/// the owner's are pinned to the Auth scheme (<see cref="KcEndpointAuthorization.RequireScheme"/>, so no other scheme, e.g. an MCP token,
/// opens them) and carry the recovery gate (<see cref="KcRecoveryRestriction"/>: a session opened with a recovery code may read and step up,
/// nothing else); the password change needs a fresh sign-in (<see cref="KcFreshSignIn"/>). Every answer is <c>Cache-Control: no-store</c>;
/// the routes that check a secret run behind the flood limit (<see cref="KcAuthFloodGate"/>). The app's callback gets each route with its
/// <see cref="KcAuthEndpointKind"/> (for its CSRF filter). The app needs <c>UseAuthentication</c> and <c>UseAuthorization</c> (behind a
/// proxy <c>UseForwardedHeaders</c> before them). Mapping needs the area switched on, else it stops with
/// <see cref="KcAuthOptions.AreaNotEnabledMessage"/>.
/// </summary>
public static class AuthEndpoints
{
    /// <param name="endpoints">The app's route builder</param>
    /// <param name="configure">Attaches the app's own conventions by <see cref="KcAuthEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonAuth(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure = null)
    {
        var auth = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth;
        if (!auth.Enabled)
        {
            throw new InvalidOperationException(KcAuthOptions.AreaNotEnabledMessage);
        }

        var flood = endpoints.ServiceProvider.GetRequiredService<KcAuthFloodGate>();
        Anonymous(endpoints.MapGet(AuthRoutes.State, SessionStateEndpoint.HandleAsync), KcAuthEndpointKind.AnonymousRead, configure);
        Anonymous(endpoints.MapPost(AuthRoutes.SetupCode, SetupEndpoints.CheckCodeAsync), KcAuthEndpointKind.AnonymousWrite, configure, flood).RequireOwnPage();
        Anonymous(endpoints.MapPost(AuthRoutes.Setup, SetupEndpoints.SetUpAsync), KcAuthEndpointKind.AnonymousWrite, configure, flood).RequireOwnPage();
        Anonymous(endpoints.MapPost(AuthRoutes.Login, SignInEndpoints.SignInAsync), KcAuthEndpointKind.AnonymousWrite, configure, flood).RequireOwnPage();
        Anonymous(endpoints.MapPost(AuthRoutes.Logout, SignInEndpoints.SignOutAsync).WithWriteKind(KcWriteKind.Ordinary), KcAuthEndpointKind.AnonymousWrite, configure);
        // Filters run in the order they are added: this one must come before the proof is checked.
        Owner(endpoints.MapPost(AuthRoutes.Password, OwnerAccountEndpoints.ChangePasswordAsync), auth.SchemeName, KcAuthEndpointKind.OwnerWrite, configure, flood)
            .RefusedAtHouse()
            .RequireOwnPage()
            .AddEndpointFilter(OwnerAccountEndpoints.RefuseBeforeProofAsync)
            .RequireFreshOwnerSignIn();
        Owner(endpoints.MapGet(AuthRoutes.EventsReset, OwnerAccountEndpoints.ResetStandsAsync).AllowRecoveryRestrictedSession(), auth.SchemeName, KcAuthEndpointKind.OwnerRead, configure);
        // A post, so that a browser names its origin with it: where every action takes its own proof, reading the log is one.
        var log = Owner(
            endpoints.MapPost(AuthRoutes.Events, OwnerAccountEndpoints.ListEventsAsync).AllowRecoveryRestrictedSession().WithWriteKind(KcWriteKind.Ordinary),
            auth.SchemeName, KcAuthEndpointKind.OwnerRead, configure);
        if (auth.OwnProofPerAction)
        {
            // No passkey, as for every route of the sign-in.
            log.RequireFreshOwnerSignIn();
        }
        Anonymous(endpoints.MapPost(AuthRoutes.SetupAuthenticator, SecondFactorEndpoints.StartSetupEnrolmentAsync), KcAuthEndpointKind.AnonymousWrite, configure, flood).RequireOwnPage();
        Owner(endpoints.MapGet(AuthRoutes.SecondFactor, SecondFactorEndpoints.StatusAsync).AllowRecoveryRestrictedSession(), auth.SchemeName, KcAuthEndpointKind.OwnerRead, configure);
        Owner(endpoints.MapPost(AuthRoutes.StepUp, SecondFactorEndpoints.StepUpAsync).AllowRecoveryRestrictedSession(), auth.SchemeName, KcAuthEndpointKind.OwnerWrite, configure, flood)
            .RefusedAtHouse()
            .RequireOwnPage();
        Fresh(endpoints.MapPost(AuthRoutes.TotpEnrolment, SecondFactorEndpoints.StartEnrolmentAsync), auth.SchemeName, configure, flood)
            .WithMetadata(KcOwnProofPasswordAloneMetadata.Instance);
        Fresh(endpoints.MapPost(AuthRoutes.Totp, SecondFactorEndpoints.ConfirmEnrolmentAsync), auth.SchemeName, configure, flood)
            .WithMetadata(KcOwnProofExemptMetadata.Instance);
        Fresh(endpoints.MapPost(AuthRoutes.TotpDisable, SecondFactorEndpoints.DisableAsync), auth.SchemeName, configure, flood);
        Fresh(endpoints.MapPost(AuthRoutes.RecoveryCodes, SecondFactorEndpoints.RenewRecoveryCodesAsync), auth.SchemeName, configure, flood);
        if (auth.PasskeyOrigin is not null)
        {
            MapPasskeys(endpoints, auth.SchemeName, configure, flood);
        }

        return endpoints;
    }

    private static void MapPasskeys(
        IEndpointRouteBuilder endpoints, string scheme, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure, KcAuthFloodGate flood)
    {
        Owner(endpoints.MapGet(AuthRoutes.Passkeys, PasskeyEndpoints.ListAsync), scheme, KcAuthEndpointKind.OwnerRead, configure);
        Fresh(endpoints.MapPost(AuthRoutes.PasskeyOptions, PasskeyEndpoints.StartAddingAsync), scheme, configure, flood);
        Fresh(endpoints.MapPost(AuthRoutes.Passkeys, PasskeyEndpoints.AddAsync), scheme, configure, flood)
            .WithMetadata(KcOwnProofExemptMetadata.Instance);
        Fresh(endpoints.MapDelete(AuthRoutes.Passkey, PasskeyEndpoints.RemoveAsync), scheme, configure, flood);
        var challenges = endpoints.ServiceProvider.GetRequiredService<PasskeyFloodGate>().Gate;
        Owner(endpoints.MapPost(AuthRoutes.PasskeyProof, PasskeyEndpoints.StartProofAsync), scheme, KcAuthEndpointKind.OwnerWrite, configure, challenges)
            .RefusedAtHouse()
            .RequireOwnPage();
    }

    internal static RouteHandlerBuilder Anonymous(
        RouteHandlerBuilder builder, KcAuthEndpointKind kind, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure, KcAuthFloodGate? flood = null)
    {
        builder.AllowAnonymous();
        return Common(builder, kind, configure, flood);
    }

    internal static RouteHandlerBuilder Owner(
        RouteHandlerBuilder builder, string scheme, KcAuthEndpointKind kind, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure,
        KcAuthFloodGate? flood = null)
    {
        builder.RequireScheme(scheme).RequireUnrestrictedOwnerSession();
        return Common(builder, kind, configure, flood);
    }

    private static RouteHandlerBuilder Fresh(
        RouteHandlerBuilder builder, string scheme, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure, KcAuthFloodGate flood) =>
        Owner(builder, scheme, KcAuthEndpointKind.OwnerWrite, configure, flood).RefusedAtHouse().RequireFreshOwnerSignIn();

    private static RouteHandlerBuilder Common(
        RouteHandlerBuilder builder, KcAuthEndpointKind kind, Action<RouteHandlerBuilder, KcAuthEndpointKind>? configure, KcAuthFloodGate? flood)
    {
        builder.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = AuthEndpointTexts.NoStore;
            return await next(context);
        });
        if (flood is not null)
        {
            builder.AddEndpointFilter(flood.FilterAsync);
        }

        configure?.Invoke(builder, kind);
        return builder;
    }
}