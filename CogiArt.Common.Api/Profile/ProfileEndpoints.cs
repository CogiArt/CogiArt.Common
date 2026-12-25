// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Endpoints;
using System.Net.Mime;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Profile;

/// <summary>
/// Maps the profile area: the name and the picture of the owner. The picture is a raw <c>image/jpeg</c> body that must pass
/// <see cref="SharedPictureRules"/> (else 400, 415 for another content type); it is stored as sent and never decoded. The library sets
/// no policy: the app's callback attaches its own by the <see cref="KcEndpointKind"/>.
/// </summary>
public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonProfile(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Profile.Enabled)
        {
            throw new InvalidOperationException(KcProfileOptions.NotEnabledMessage);
        }

        configure(
            routes.MapGet(ProfileRoutes.Profile, async (IOwnerProfileStore store, CancellationToken cancellationToken) =>
            {
                var profile = await store.FindAsync(cancellationToken);
                return new ProfileSummary(profile?.Name ?? string.Empty, profile?.Picture is not null);
            }).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(routes.MapGet(ProfileRoutes.Picture, PictureAsync).AllowRecoveryRestrictedSession(), KcEndpointKind.Read);

        configure(
            routes.MapPut(ProfileRoutes.Name, SaveNameAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(ProfileRoutes.MaxNameBodyBytes)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        configure(
            routes.MapPut(ProfileRoutes.Picture, SavePictureAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SharedPictureRules.MaxBytes)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        configure(
            routes.MapDelete(ProfileRoutes.Picture, async (IOwnerProfileStore store, CancellationToken cancellationToken) =>
            {
                await store.SavePictureAsync(null, cancellationToken);
                return Results.NoContent();
            }).WithWriteKind(KcWriteKind.Ordinary),
            KcEndpointKind.Destructive);

        return routes;
    }

    private static async Task<IResult> PictureAsync(HttpContext context, IOwnerProfileStore store, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = AuthEndpointTexts.NoStore;
        if ((await store.FindAsync(cancellationToken))?.Picture is not { } picture)
        {
            return Results.NotFound();
        }

        context.Response.Headers.XContentTypeOptions = KcSecurityHeadersMiddleware.ContentTypeOptions;
        return Results.Bytes(picture, MediaTypeNames.Image.Jpeg);
    }

    private static async Task<IResult> SaveNameAsync(
        HttpRequest request, IOwnerProfileStore store, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<ProfileNameInput>(
            request, ProfileRoutes.MaxNameBodyBytes, json.Value.SerializerOptions, ProfileRoutes.BodyKey, ProfileRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        await store.SaveNameAsync(TextSanitizer.CleanName(input.Name, AppLinkLimits.NameLength), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> SavePictureAsync(
        HttpRequest request, IOwnerProfileStore store, CancellationToken cancellationToken)
    {
        if (!string.Equals(request.ContentType, MediaTypeNames.Image.Jpeg, StringComparison.OrdinalIgnoreCase))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (request.ContentLength > SharedPictureRules.MaxBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var buffer = new byte[SharedPictureRules.MaxBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        if (length > SharedPictureRules.MaxBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var picture = buffer[..length];
        if (!SharedPictureRules.IsAcceptable(picture))
        {
            return JsonRequestBody.Refused(ProfileRoutes.PictureKey, ProfileRoutes.PictureNotValid);
        }

        await store.SavePictureAsync(picture, cancellationToken);
        return Results.NoContent();
    }
}
