// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Maps start, finish and the source's name of the linked app, and <see cref="SignInRoutes.FreshStart"/>, which needs a session of the app:
/// it asks for the owner's proof at the source. All are anonymous for the framework (there is no session yet) behind a flood limit; the
/// app's callback attaches its write guard to the writing ones. The name route answers <c>{"name": …, "returnOrigin": …}</c>: the name
/// is null without a usable link, the origin is this app's own setting, and nothing else is said about the link; it counts on a flood limit of its own, so loading the sign-in page uses up no attempt.
/// <see cref="SignInRoutes.Apps"/> answers the other apps to a full session only: 401 without one, 403 to a restricted one. Where the
/// source is among them and the app has a frame around it (the first of its own <see cref="KcHostingOptions.FrameOrigins"/>), the
/// answer names the frame as well; what the source says about a frame is never passed on.
/// Both ways also map the routes of the emergency link (<see cref="EmergencyLinkEndpoints"/>).
/// </summary>
public static class SignInLinkedEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonSignInLinked(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.LinkedEnabled || !options.Auth.Enabled)
        {
            throw new InvalidOperationException("The shared sign-in needs AppLink.LinkedEnabled and the Auth area.");
        }

        MapFreshStart(endpoints, configure);
        EmergencyLinkEndpoints.Map(endpoints, options.Auth.SchemeName, configure);
        return Map(endpoints, configure);
    }

    /// <summary>
    /// The same routes for an app that keeps its own sessions (AppLink.SignInOnlyEnabled). An app that takes no proof from the source
    /// answers <see cref="SignInRoutes.FreshStart"/> with 401.
    /// </summary>
    public static IEndpointRouteBuilder MapCogiArtCommonSignInOnly(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.SignInOnlyEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.SignInOnlyNotEnabledMessage);
        }

        using (var scope = endpoints.ServiceProvider.CreateScope())
        {
            if (!scope.ServiceProvider.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IOwnerSecurityNotices))
                && scope.ServiceProvider.GetRequiredService<ISignInAppSessions>().ReportsHouseChanges)
            {
                throw new InvalidOperationException(KcAppLinkOptions.ReportsWithoutNoticesMessage);
            }
        }

        MapFreshStart(endpoints, configure);
        EmergencyLinkEndpoints.MapForAppSessions(endpoints, configure);
        return Map(endpoints, configure);
    }

    private static void MapFreshStart(IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure) =>
        Anonymous(
            endpoints.MapPost(SignInRoutes.FreshStart, StartFreshAsync).WithWriteKind(KcWriteKind.Ordinary), endpoints.ServiceProvider.GetRequiredService<SignInFloodGate>(),
            configure);

    private static IEndpointRouteBuilder Map(
        IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var flood = endpoints.ServiceProvider.GetRequiredService<SignInFloodGate>();
        Anonymous(endpoints.MapPost(SignInRoutes.Start, StartAsync).WithWriteKind(KcWriteKind.Ordinary), flood, configure);
        Anonymous(endpoints.MapPost(SignInRoutes.Finish, FinishAsync).WithWriteKind(KcWriteKind.Ordinary), flood, configure);
        var nameFlood = new SignInFloodGate();
        var name = endpoints.MapGet(SignInRoutes.SourceName, SourceNameAsync);
        name.AllowAnonymous().AddEndpointFilter(nameFlood.FilterAsync);
        configure(name, KcEndpointKind.Read);
        // A flood limit of its own: every page load asks, and that must use up no attempt.
        var appsFlood = new SignInFloodGate();
        var apps = endpoints.MapGet(SignInRoutes.Apps, AppsAsync);
        apps.AllowAnonymous().AddEndpointFilter(appsFlood.FilterAsync);
        configure(apps, KcEndpointKind.Read);
        return endpoints;
    }

    private static void Anonymous(
        RouteHandlerBuilder builder, SignInFloodGate flood, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        builder.AllowAnonymous().AddEndpointFilter(flood.FilterAsync);
        configure(builder, KcEndpointKind.Write);
    }

    private static async Task<IResult> StartAsync(
        HttpContext context, SignInLinkedService service, SignInSessionKeeper keeper, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        await keeper.DropStaleCookiesAsync(context, cancellationToken);
        return Started(context, await service.StartAsync(KcClientAddress.KeyOf(context), cancellationToken), options.Value, json.Value);
    }

    // The route is anonymous for the framework: the app's sessions belong to no scheme of the library, so they are asked here.
    private static async Task<IResult> StartFreshAsync(
        HttpContext context, SignInLinkedService service, SignInSessionKeeper keeper, ISignInLinkedSessions sessions,
        IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        if (await sessions.CurrentSessionAsync(context, cancellationToken) is not { } session)
        {
            return Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        if (session.Restricted)
        {
            return Results.Json(
                new SignInRefusal(SignInStartReasons.Restricted), json.Value.SerializerOptions, statusCode: StatusCodes.Status403Forbidden);
        }

        await keeper.DropStaleCookiesAsync(context, cancellationToken);
        return Started(
            context, await service.StartFreshAsync(session.Id, KcClientAddress.KeyOf(context), cancellationToken), options.Value, json.Value);
    }

    private static IResult Started(HttpContext context, SignInStartOutcome outcome, CogiArtCommonOptions options, JsonOptions json)
    {
        if (outcome.Answer is null)
        {
            return Results.Json(
                new SignInRefusal(outcome.Refusal!), json.SerializerOptions, statusCode: StatusCodes.Status409Conflict);
        }

        SignInAttemptCookie.Write(context, options.Hosting.Mode, outcome.LinkId, outcome.Answer.AttemptId, outcome.Verifier!);
        return Results.Json(outcome.Answer, json.SerializerOptions);
    }

    private static async Task<IResult> SourceNameAsync(
        HttpContext context, SignInLinkReader links, AppLinkThisMachineDialer dialer, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        var source = await links.ReadAsync(cancellationToken);
        var name = links.Open(source) is { } link && await IsOfferedAsync(link, dialer, options.Value, cancellationToken)
            ? source!.SourceName
            : null;
        return Results.Json(new SignInSourceName(name, options.Value.AppLink.ReturnOriginFor(options.Value.Hosting)), json.Value.SerializerOptions);
    }

    // The route is anonymous for the framework, as StartFreshAsync: the session is asked here, before anything is read or asked.
    private static async Task<IResult> AppsAsync(
        HttpContext context, ISignInLinkedSessions sessions, SignInAppsService apps, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        if (await sessions.CurrentSessionAsync(context, cancellationToken) is not { } session)
        {
            // Signed in, but the owner does not sign in at the source: there is nothing to switch to, and it is no signed-out state.
            return await sessions.HasSessionAsync(context)
                ? Results.Json(SignInAppList.Empty, json.Value.SerializerOptions)
                : Results.StatusCode(StatusCodes.Status401Unauthorized);
        }

        return session.Restricted
            ? Results.Json(
                new SignInRefusal(SignInStartReasons.Restricted), json.Value.SerializerOptions, statusCode: StatusCodes.Status403Forbidden)
            : Results.Json(Framed(await apps.ReadAsync(cancellationToken), options.Value.Hosting), json.Value.SerializerOptions);
    }

    private static SignInAppList Framed(SignInAppList list, KcHostingOptions hosting) =>
        list with
        {
            Frame = list.Apps.Any(app => app.Role == SignInAppRules.SourceRole)
                ? (hosting.FrameOrigins ?? []).Select(KcAllowedOrigins.Normalize).FirstOrDefault(origin => origin is not null)
                : null,
        };

    // The sign-in dials this computer only, so it is offered for a source that can be there: one root attested, or in the local mode one
    // whose name leads nowhere else.
    private static async Task<bool> IsOfferedAsync(
        SignInActiveLink link, AppLinkThisMachineDialer dialer, CogiArtCommonOptions options, CancellationToken cancellationToken)
    {
        if (link.SameServer || options.Hosting.IsServer)
        {
            return link.SameServer;
        }

        try
        {
            await dialer.AddressesAsync(new Uri(link.Address).IdnHost, cancellationToken);
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static async Task<IResult> FinishAsync(
        HttpRequest request, SignInLinkedService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var context = request.HttpContext;
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        var (input, refusal) = await JsonRequestBody.ReadAsync<SignInFinishInput>(
            request, SignInRoutes.MaxBodyBytes, json.Value.SerializerOptions, SignInRoutes.BodyKey, SignInRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var outcome = await service.FinishAsync(context, input.AttemptId, input.Release, cancellationToken);
        if (outcome.Refusal is { } reason)
        {
            return Results.Json(new SignInRefusal(reason), json.Value.SerializerOptions, statusCode: StatusCodes.Status409Conflict);
        }

        return outcome.Kind == SignInKind.Fresh
            ? Results.Json(new SignInFinishAnswer(SignInKinds.Text(outcome.Kind)), json.Value.SerializerOptions)
            : Results.NoContent();
    }
}
