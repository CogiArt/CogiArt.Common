// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Net.Http.Headers;

namespace Klacks.Common.Demo.Api.FakeStt;

/// <summary>
/// A stand-in for the local speech service (Klacks.Stt) below <c>/fake-stt/</c>, so the demo runs without the real service, without
/// a key and without any outside call: <c>GET health</c> answers 200, <c>GET v1/models</c> lists the two local recognition models in
/// the service's shape (<c>{"data":[{"id":…}]}</c>), and <c>POST v1/audio/transcriptions</c> ignores the audio and answers a fixed
/// demo sentence in the language of the form field <c>language</c> (lower case, without a full stop, with one mishearing of a demo
/// name and, in German, a filler), so the name list, the cleanup and the AI correction each have something to do. Like the real
/// service it refuses every request that carries an <c>Origin</c> header (403), so a browser can never call it directly.
/// </summary>
public static class FakeSttEndpoints
{
    public const string Prefix = "/fake-stt";

    private const string LanguageField = "language";
    private const string FallbackLanguage = "en";

    private static readonly string[] ModelIds = ["parakeet-tdt-0.6b-v3-int8", "ribbon-1-int8"];

    private static readonly IReadOnlyDictionary<string, string> Sentences = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["de"] = $"äh wir treffen uns morgen mit {DemoSpeechBuiltIns.MirabelleMishearing} im büro am see",
        ["en"] = $"please send the draft to {DemoSpeechBuiltIns.MirabelleMishearing} before lunch today",
        ["fr"] = $"envoie le brouillon à {DemoSpeechBuiltIns.MirabelleMishearing} avant le déjeuner",
        ["it"] = $"manda la bozza a {DemoSpeechBuiltIns.MirabelleMishearing} prima di pranzo",
    };

    public static IEndpointRouteBuilder MapFakeStt(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Prefix).AddEndpointFilter(RefuseBrowserCalls);
        group.MapGet("health", () => Results.Ok());
        group.MapGet("v1/models", () => Results.Json(new { data = ModelIds.Select(id => new { id }) }));
        group.MapPost("v1/audio/transcriptions", TranscribeAsync).DisableAntiforgery();
        return routes;
    }

    private static async Task<IResult> TranscribeAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        var form = await request.ReadFormAsync(cancellationToken);
        var language = form[LanguageField].ToString();
        var sentence = Sentences.TryGetValue(language, out var found) ? found : Sentences[FallbackLanguage];
        return Results.Json(new { text = sentence });
    }

    private static async ValueTask<object?> RefuseBrowserCalls(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.Request.Headers.ContainsKey(HeaderNames.Origin)
            ? Results.StatusCode(StatusCodes.Status403Forbidden)
            : await next(context);
}
