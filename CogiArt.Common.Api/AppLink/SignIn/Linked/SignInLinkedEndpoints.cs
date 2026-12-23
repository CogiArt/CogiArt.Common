// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Maps start and finish of the linked app. Both are anonymous (there is no session yet) behind their own flood limit; the app's
/// callback attaches its write guard to them.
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

        var flood = endpoints.ServiceProvider.GetRequiredService<SignInFloodGate>();
        Anonymous(endpoints.MapPost(SignInRoutes.Start, StartAsync), flood, configure);
        Anonymous(endpoints.MapPost(SignInRoutes.Finish, FinishAsync), flood, configure);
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
        var outcome = await service.StartAsync(cancellationToken);
        if (outcome.Answer is null)
        {
            return Results.Json(
                new SignInStartRefusal(outcome.Refusal!), json.Value.SerializerOptions, statusCode: StatusCodes.Status409Conflict);
        }

        SignInAttemptCookie.Write(context, options.Value.Hosting.Mode, outcome.Answer.AttemptId, outcome.Verifier!);
        return Results.Json(outcome.Answer, json.Value.SerializerOptions);
    }

    private static async Task<IResult> FinishAsync(
        HttpRequest request, SignInLinkedService service, IOptions<CogiArtCommonOptions> options, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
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

        var mode = options.Value.Hosting.Mode;
        var cookie = SignInAttemptCookie.Read(context, mode, input.AttemptId);
        if (!await service.FinishAsync(context, input.AttemptId, cookie, input.Release, cancellationToken))
        {
            return Results.StatusCode(StatusCodes.Status409Conflict);
        }

        SignInAttemptCookie.Delete(context, mode, input.AttemptId);
        return Results.NoContent();
    }
}
