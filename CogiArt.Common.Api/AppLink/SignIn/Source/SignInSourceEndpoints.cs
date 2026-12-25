// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Maps the source's sign-in routes. <see cref="SignInRoutes.Approve"/> reads the owner's session itself and answers signed-out
/// without one; the app's callback attaches its write guard to it. The other three accept the link token only.
/// </summary>
public static class SignInSourceEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonSignInSource(
        this IEndpointRouteBuilder endpoints, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.SourceEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.SourceNotEnabledMessage);
        }

        var approve = endpoints.MapPost(SignInRoutes.Approve, ApproveAsync).WithWriteKind(KcWriteKind.Ordinary);
        approve.AllowAnonymous();
        configure(approve, KcEndpointKind.Write);
        LinkTokenOnly(endpoints.MapPost(SignInRoutes.Collect, CollectAsync).WithWriteKind(KcWriteKind.Program));
        LinkTokenOnly(endpoints.MapPost(SignInRoutes.Status, StatusAsync).WithWriteKind(KcWriteKind.Program));
        LinkTokenOnly(endpoints.MapPost(SignInRoutes.SignOff, SignOffAsync).WithWriteKind(KcWriteKind.Program));
        return endpoints;
    }

    private static void LinkTokenOnly(RouteHandlerBuilder builder) =>
        builder.WithMetadata(AppLinkEndpointMetadata.Instance)
            .WithMetadata(new AuthorizeAttribute(KcAppLinkAuthentication.PolicyName)
            {
                AuthenticationSchemes = KcAppLinkAuthentication.SchemeName,
            });

    private static async Task<IResult> ApproveAsync(
        HttpRequest request, SignInSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        NoStore(request.HttpContext);
        var (input, refusal) = await ReadAsync<SignInApproveInput>(request, json, cancellationToken);
        return input is null
            ? refusal!
            : Results.Json(
                await service.ApproveAsync(request.HttpContext, input, cancellationToken), json.Value.SerializerOptions);
    }

    private static Task<IResult> CollectAsync(
        HttpRequest request, SignInSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
        SealedAsync<SignInCollectRequest>(
            request, json, input => input.Kind, _ => true,
            (linkId, kind, input, number) => service.CollectAsync(linkId, kind, input, number, cancellationToken), cancellationToken);

    private static Task<IResult> StatusAsync(
        HttpRequest request, SignInSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
        SealedAsync<SignInStatusRequest>(
            request, json, input => input.Kind,
            IsValid,
            (linkId, kind, input, number) => service.StatusAsync(linkId, kind, input, number, cancellationToken), cancellationToken);

    private static bool IsValid(SignInStatusRequest input) =>
        (input.SessionReference is null || SignInSessionReference.IsValid(input.SessionReference))
        && (input.VerifierHash is null
            || (input.Kind == SignInKinds.Fresh && input.SessionReference is null && input.AttemptId != Guid.Empty
                && SignInRequest.IsHash(input.VerifierHash)));

    private static Task<IResult> SignOffAsync(
        HttpRequest request, SignInSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
        SealedAsync<SignInSignOffRequest>(
            request, json, input => input.Kind, input => SignInSessionReference.IsValid(input.SessionReference),
            (linkId, kind, input, number) => service.SignOffAsync(linkId, kind, input, number, cancellationToken), cancellationToken);

    private static async Task<IResult> SealedAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, Func<TInput, string> kindOf, Func<TInput, bool> isValid,
        Func<Guid, SignInKind, TInput, byte[], Task<AppLinkSealedResponse?>> answer, CancellationToken cancellationToken)
        where TInput : class
    {
        var context = request.HttpContext;
        NoStore(context);
        var number = request.Headers[AppLinkRoutes.RequestNumberHeader].ToString();
        if (!Base64Url.IsValid(number, out var length) || length != AppLinkProtocol.RequestNumberBytes)
        {
            return Results.BadRequest();
        }

        var (input, refusal) = await ReadAsync<TInput>(request, json, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (SignInKinds.Parse(kindOf(input)) is not { } kind || !isValid(input))
        {
            return Results.BadRequest();
        }

        var linkId = Guid.Parse(context.User.FindFirst(KcAppLinkAuthentication.LinkIdClaim)!.Value);
        var response = await answer(linkId, kind, input, Base64Url.DecodeFromChars(number));
        return response is null
            ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : Results.Json(response, json.Value.SerializerOptions);
    }

    private static Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, SignInRoutes.MaxBodyBytes, json.Value.SerializerOptions, SignInRoutes.BodyKey, SignInRoutes.BodyNotValid,
            cancellationToken);

    private static void NoStore(HttpContext context) => context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
}
