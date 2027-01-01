// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth.Endpoints;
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

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// Maps the confirmation: <c>GET</c> says what there is to confirm (404 when it is unknown or settled), <c>POST</c> with
/// its tag confirms exactly that on the app's own page, without a password (<see cref="KcOwnPage"/>): 204 done, 409 it is another one by
/// now, 404 no longer open. Closed to a restricted session. The content comes from the app's <see cref="IKcConfirmSource"/>. The library
/// sets no policy: the app's callback attaches its own by the <see cref="KcEndpointKind"/>.
/// </summary>
public static partial class KcConfirmEndpoints
{
    internal const string SourceMissingMessage =
        "The confirmation needs the app's IKcConfirmSource: register one before mapping MapCogiArtCommonConfirm.";

    /// <param name="routes">The app's routes</param>
    /// <param name="configure">Attaches the owner policy of the app to each endpoint</param>
    public static IEndpointRouteBuilder MapCogiArtCommonConfirm(
        this IEndpointRouteBuilder routes, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        if (!IsUsed(routes.ServiceProvider))
        {
            throw new InvalidOperationException(SourceMissingMessage);
        }

        configure = KcOwnerEndpoints.Marked(configure);
        configure(routes.MapGet(KcConfirmRoutes.Item, ShowAsync), KcEndpointKind.Read);
        configure(
            routes.MapPost(KcConfirmRoutes.Item, ConfirmAsync).RequireOwnPage()
                .WithMetadata(new RequestSizeLimitAttribute(KcConfirmRoutes.MaxBodyBytes)),
            KcEndpointKind.Write);
        return routes;
    }

    internal static bool IsUsed(IServiceProvider services) =>
        services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IKcConfirmSource));

    private static async Task<IResult> ShowAsync(
        string reference, HttpContext http, IKcConfirmSource source, KcConfirmLanguage language, CancellationToken cancellationToken)
    {
        language.Take(http.Request.Headers[KcConfirmRoutes.LanguageHeader]);
        http.Response.Headers.CacheControl = AuthEndpointTexts.NoStore;
        return await FindAsync(source, reference, cancellationToken) is { } shown
            ? Results.Ok(new KcConfirmSummary(shown.Title, shown.Text, TagOf(reference, shown), shown.Details, shown.DetailsOpen))
            : Results.NotFound();
    }

    private static async Task<IResult> ConfirmAsync(
        string reference, HttpRequest request, IKcConfirmSource source, KcConfirmLanguage language, IOptions<JsonOptions> json, IOptions<CogiArtCommonOptions> options,
        CancellationToken cancellationToken)
    {
        // Also without frame origins, where the kind of the route alone asks for nothing.
        if (!KcOriginRuleMiddleware.IsFromOwnPage(request, options.Value.Hosting))
        {
            return KcOwnPage.Refused(request.HttpContext);
        }

        var (input, refusal) = await JsonRequestBody.ReadAsync<KcConfirmInput>(
            request, KcConfirmRoutes.MaxBodyBytes, json.Value.SerializerOptions, KcConfirmRoutes.BodyKey, KcConfirmRoutes.BodyNotValid,
            cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        language.Take(request.Headers[KcConfirmRoutes.LanguageHeader]);
        if (await FindAsync(source, reference, cancellationToken) is not { } shown)
        {
            return Results.NotFound();
        }

        if (!string.Equals(input.Tag, TagOf(reference, shown), StringComparison.Ordinal))
        {
            return Results.StatusCode(StatusCodes.Status409Conflict);
        }

        return await source.ConfirmAsync(reference, shown, cancellationToken) switch
        {
            KcConfirmResult.Done => Results.NoContent(),
            KcConfirmResult.Changed => Results.StatusCode(StatusCodes.Status409Conflict),
            KcConfirmResult.Unavailable => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            _ => Results.NotFound(),
        };
    }

    private static async Task<KcConfirmation?> FindAsync(IKcConfirmSource source, string reference, CancellationToken cancellationToken) =>
        ReferenceRegex().IsMatch(reference) ? await source.FindAsync(reference, cancellationToken) : null;

    private static string TagOf(string reference, KcConfirmation shown) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { reference, shown.Title, shown.Text, shown.Version, shown.Details })));

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,128}\z")]
    private static partial Regex ReferenceRegex();
}
