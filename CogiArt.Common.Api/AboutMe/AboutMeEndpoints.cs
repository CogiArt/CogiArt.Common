// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Maps the owner's own details: all fields with their limits, one field to keep or delete, and everything at once. The library sets
/// no policy: the app's callback attaches its own by the <see cref="KcEndpointKind"/>.
/// </summary>
public static class AboutMeEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonAboutMe(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        if (!routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.AboutMe.Enabled)
        {
            throw new InvalidOperationException(KcAboutMeOptions.NotEnabledMessage);
        }

        configure(
            routes.MapGet(AboutMeRoutes.AboutMe, async (
                IOwnerAboutMeStore store, IOptions<CogiArtCommonOptions> options, HttpContext context, CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                var details = await store.ReadAllAsync(cancellationToken);
                return new AboutMeView
                {
                    ChangedUtc = await store.ReadChangedUtcAsync(cancellationToken),
                    Fields = AboutMeFields.All.Select(field => new AboutMeFieldView
                    {
                        Key = AboutMeFields.Key(field),
                        MaxLength = AboutMeFields.MaxLength(field),
                        Value = details.Of(field) ?? string.Empty,
                        Recipients = options.Value.AboutMe.NamesFor(field),
                    }).ToList(),
                };
            }).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(AboutMeRoutes.AboutMe, SaveAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(AboutMeRoutes.MaxBodyBytes)),
            KcEndpointKind.Write);

        configure(
            routes.MapDelete(AboutMeRoutes.AboutMe, async (IOwnerAboutMeStore store, CancellationToken cancellationToken) =>
            {
                await store.DeleteAllAsync(cancellationToken);
                return Results.NoContent();
            }).WithWriteKind(KcWriteKind.Ordinary),
            KcEndpointKind.Destructive);

        return routes;
    }

    private static async Task<IResult> SaveAsync(
        HttpRequest request, IOwnerAboutMeStore store, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<AboutMeInput>(
            request, AboutMeRoutes.MaxBodyBytes, json.Value.SerializerOptions, AboutMeRoutes.BodyKey, AboutMeRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (AboutMeFields.Parse(input.Key) is not { } field)
        {
            return JsonRequestBody.Refused(AboutMeRoutes.FieldKey, AboutMeRoutes.UnknownField);
        }

        if (AboutMeRules.Clean(field, input.Value) is not { } value)
        {
            return JsonRequestBody.Refused(AboutMeRoutes.ValueKey, AboutMeRoutes.ValueNotValid);
        }

        await store.SaveAsync(field, value, cancellationToken);
        return Results.NoContent();
    }
}
