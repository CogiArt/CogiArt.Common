// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Maps the two answers of the owner to a linked app's request for a proof: <see cref="SignInRoutes.ApproveFresh"/>, which demands
/// the owner's own proof every time, and <see cref="SignInRoutes.Refuse"/>. Both accept the owner's session scheme only, unlike
/// <see cref="SignInRoutes.Approve"/>, which asks no more than a session and says so itself.
/// </summary>
public static class SignInFreshEndpoints
{
    /// <param name="endpoints">The app's route builder</param>
    /// <param name="ownerScheme">The scheme of the library's Auth area; the proof is checked against its session</param>
    /// <param name="configure">Attaches the app's own rules, such as its write guard, by <see cref="KcEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonSignInFresh(
        this IEndpointRouteBuilder endpoints, string ownerScheme, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.FreshProofEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.FreshProofNotEnabledMessage);
        }

        AppLinkOwnerRoutes.Require(endpoints, options, ownerScheme, KcAppLinkFreshSignIn.LibraryAuth);
        // The proof is asked for in the handler, after everything else that could refuse the request. No passkey: it confirms one action,
        // and this yes counts for a time in the linked app.
        SignInRightEndpoints.Owner(
            endpoints.MapPost(SignInRoutes.ApproveFresh, ApproveAsync).WithMetadata(KcFreshSignInMetadata.Instance), ownerScheme,
            KcEndpointKind.SecretWrite, configure);
        SignInRightEndpoints.Owner(
            endpoints.MapPost(SignInRoutes.Refuse, RefuseAsync).WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSession(), ownerScheme, KcEndpointKind.Write,
            configure);
        return endpoints;
    }

    private static async Task<IResult> ApproveAsync(
        HttpRequest request, SignInFreshProofService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var http = request.HttpContext;
        var (input, invalid) = await ReadAsync(request, json, cancellationToken);
        if (input is null)
        {
            return invalid!;
        }

        if (await service.RefusalAsync(http, input, cancellationToken) is { } refused)
        {
            return Results.Json(refused, json.Value.SerializerOptions);
        }

        return await KcFreshSignIn.RefusalAsync(http)
            ?? Results.Json(await service.ApproveAsync(http, input, cancellationToken), json.Value.SerializerOptions);
    }

    private static async Task<IResult> RefuseAsync(
        HttpRequest request, SignInFreshProofService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, invalid) = await ReadAsync(request, json, cancellationToken);
        return input is null
            ? invalid!
            : Results.Json(await service.RefuseAsync(request.HttpContext, input, cancellationToken), json.Value.SerializerOptions);
    }

    private static Task<(SignInApproveInput? Input, IResult? Refusal)> ReadAsync(
        HttpRequest request, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
        JsonRequestBody.ReadAsync<SignInApproveInput>(
            request, SignInRoutes.MaxBodyBytes, json.Value.SerializerOptions, SignInRoutes.BodyKey, SignInRoutes.BodyNotValid,
            cancellationToken);
}
