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
                IOwnerAboutMeStore store, IAboutMeAppMarks marks, IOptions<CogiArtCommonOptions> options, HttpContext context,
                CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                var rows = await store.ReadRowsAsync(cancellationToken);
                var recipients = options.Value.AboutMe.Recipients;
                IReadOnlyList<string> linked = recipients.Count == 0 ? [] : await marks.ReadActiveKindsAsync(cancellationToken);
                IReadOnlyList<(string AppKind, string Rights)> rights = recipients.Count == 0 ? [] : await marks.ReadRightsAsync(cancellationToken);
                return new AboutMeView
                {
                    Unlinked = recipients.Where(recipient => !linked.Contains(recipient.AppKind)).Select(recipient => recipient.Name).ToList(),
                    ChangedUtc = await store.ReadChangedUtcAsync(cancellationToken),
                    Kinds = AboutMeKinds.Shown.Select(kind => new AboutMeKindView
                    {
                        Key = AboutMeKinds.Key(kind),
                        Multiple = AboutMeKinds.Multiple(kind),
                        MaxLength = AboutMeKinds.MaxLength(kind),
                        Labelled = AboutMeKinds.Labelled(kind),
                        Recipients = options.Value.AboutMe.NamesFor(kind),
                        MaskRecipients = options.Value.AboutMe.MaskNamesFor(kind, rights),
                        Rows = rows.Where(row => row.Kind == AboutMeKinds.Key(kind)).Select(row => new AboutMeRowView
                        {
                            Id = row.Id,
                            Value = row.Value,
                            Label = row.Label,
                            Origin = row.Origin,
                            ChangedUtc = DateTime.SpecifyKind(row.ChangedUtc, DateTimeKind.Utc),
                        }).ToList(),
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
        HttpRequest request, IOwnerAboutMeStore store, IOptions<JsonOptions> json, TimeProvider time, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<AboutMeInput>(
            request, AboutMeRoutes.MaxBodyBytes, json.Value.SerializerOptions, AboutMeRoutes.BodyKey, AboutMeRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        if (AboutMeKinds.Parse(input.Key) is not { } kind || !AboutMeKinds.Shown.Contains(kind))
        {
            return JsonRequestBody.Refused(AboutMeRoutes.FieldKey, AboutMeRoutes.UnknownField);
        }

        if (AboutMeRules.Clean(kind, input.Value, time.GetUtcNow().Year) is not { } value)
        {
            return JsonRequestBody.Refused(AboutMeRoutes.ValueKey, AboutMeRoutes.ValueNotValid);
        }

        if (AboutMeRules.CleanLabel(kind, input.Label) is not { } label)
        {
            return JsonRequestBody.Refused(AboutMeRoutes.LabelKey, AboutMeRoutes.LabelNotValid);
        }

        return await store.SaveAsync(kind, input.Id, value, label, cancellationToken)
            ? Results.NoContent()
            : JsonRequestBody.Refused(AboutMeRoutes.RowKey, AboutMeRoutes.RowNotValid);
    }
}
