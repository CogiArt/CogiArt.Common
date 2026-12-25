// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The use of an emergency link (anonymous, behind a flood limit of its own, so strangers use up neither the other sign-ins' attempts nor
/// each other's) and the owner's notices of it, which a restricted session cannot read or confirm.
/// </summary>
internal static class EmergencyLinkEndpoints
{
    /// <summary>For an app with the library's sessions.</summary>
    internal static void Map(IEndpointRouteBuilder endpoints, string ownerScheme, Action<RouteHandlerBuilder, KcEndpointKind> configure) =>
        Map(endpoints, notices => notices.RequireScheme(ownerScheme).RequireUnrestrictedOwnerSession(), configure);

    /// <summary>For an app with sessions of its own, which says whether a request has an unrestricted one.</summary>
    internal static void MapForAppSessions(IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure) =>
        Map(endpoints, notices => notices.RequireUnrestrictedOwnerSession().AddEndpointFilter(RequireUnrestrictedAppSessionAsync), configure);

    private static void Map(
        IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder> protect, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var flood = new SignInFloodGate();
        var once = endpoints.MapPost(SignInRoutes.Once, UseAsync);
        once.AllowAnonymous().AddEndpointFilter(flood.FilterAsync).RequireOwnPage();
        configure(once, KcEndpointKind.Write);
        var notices = endpoints.MapGet(SignInRoutes.OnceNotices, NoticesAsync);
        protect(notices);
        configure(notices, KcEndpointKind.Read);
        var seen = endpoints.MapPost(SignInRoutes.OnceNoticeSeen, SeenAsync).WithWriteKind(KcWriteKind.Ordinary);
        protect(seen);
        configure(seen, KcEndpointKind.Write);
    }

    private static async ValueTask<object?> RequireUnrestrictedAppSessionAsync(
        EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        var app = http.RequestServices.GetRequiredService<ISignInAppSessions>();
        return await app.EmergencySessionOfAsync(http) is null && await app.HasUnrestrictedSessionAsync(http)
            ? await next(invocation)
            : Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> UseAsync(
        HttpRequest request, IEmergencyLinkSignIn signIn, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        request.HttpContext.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        var (input, refusal) = await JsonRequestBody.ReadAsync<EmergencyLinkInput>(
            request, SignInRoutes.MaxBodyBytes, json.Value.SerializerOptions, SignInRoutes.BodyKey, SignInRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        return await signIn.SignInAsync(request.HttpContext, input.Value, cancellationToken)
            ? Results.NoContent()
            : Results.StatusCode(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> NoticesAsync(
        HttpContext context, IEmergencyLinkRepository links, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
        var unseen = await links.ListUnseenAsync(cancellationToken);
        return Results.Json(unseen.Select(link => new EmergencyLinkNotice(link.Id, link.UsedUtc!.Value)).ToList(), json.Value.SerializerOptions);
    }

    private static async Task<IResult> SeenAsync(Guid id, IEmergencyLinkRepository links, TimeProvider time) =>
        await links.MarkSeenAsync(id, time.GetUtcNow().UtcDateTime) ? Results.NoContent() : Results.NotFound();
}
