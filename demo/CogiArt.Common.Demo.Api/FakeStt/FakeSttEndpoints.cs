// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// A stand-in for the local speech service (Klacks.Stt) below <c>/fake-stt/</c>, so the demo runs without the real service, without
/// a key and without any outside call: <c>GET health</c> answers 200, <c>GET v1/models</c> lists the installed models in the
/// service's shape (<c>{"data":[{"id":…}]}</c>), <c>POST v1/models/{id}</c> installs one like the real service, only with its admin key
/// <see cref="DemoSettings.FakeSttAdminKey"/> (401 otherwise, like a client key on the real service)
/// (<see cref="FakeSttModels"/>, <c>Demo:Speech:InstallMode</c>), and <c>POST v1/audio/transcriptions</c> ignores the audio and answers a fixed
/// demo sentence in the language of the form field <c>language</c> (lower case, without a full stop, with one mishearing of a demo
/// name and, in German, a filler), so the name list, the cleanup and the AI correction each have something to do. The voice:
/// the voice model is one of the installed models and <c>POST v1/audio/speech</c> checks the JSON (<c>input</c>, <c>voice</c> one of
/// the offered voices, <c>language</c>; 400 otherwise) and answers <see cref="DemoWav"/>, all as <c>Demo:Speech:VoiceMode</c> says
/// (<see cref="DemoVoiceMode"/>: busy answers 429, missing lists no voice and answers 503 <c>model_not_installed</c>). Like the real
/// service it refuses every request that carries an <c>Origin</c> header (403), so a browser can never call it directly.
/// </summary>
public static class FakeSttEndpoints
{
    public const string Prefix = "/fake-stt";

    private const string LanguageField = "language";
    private const string FallbackLanguage = "en";

    private const string WavMediaType = "audio/wav";
    private const string InputField = "input";
    private const string VoiceField = "voice";
    private const string ModelNotInstalledCode = "model_not_installed";
    private const string DownloadFailedCode = "download_failed";
    private const string AdminAuthorization = "Bearer " + DemoSettings.FakeSttAdminKey;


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
        group.MapGet("v1/models", (FakeSttModels models) => Results.Json(new { data = models.Installed().Select(id => new { id }) }));
        group.MapPost("v1/models/{**id}", InstallAsync);
        group.MapPost("v1/audio/transcriptions", TranscribeAsync).DisableAntiforgery();
        group.MapPost("v1/audio/speech", SpeakAsync);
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

    private static async Task<IResult> InstallAsync(string id, HttpRequest request, FakeSttModels models, CancellationToken cancellationToken) =>
        !string.Equals(request.Headers.Authorization.ToString(), AdminAuthorization, StringComparison.Ordinal)
            ? Results.StatusCode(StatusCodes.Status401Unauthorized)
            : await models.InstallAsync(Uri.UnescapeDataString(id), cancellationToken) switch
        {
            StatusCodes.Status502BadGateway => Results.Json(
                new { error = new { code = DownloadFailedCode } }, statusCode: StatusCodes.Status502BadGateway),
            var status => Results.StatusCode(status),
        };

    private static string VoiceMode(IConfiguration configuration) =>
        configuration[DemoSettings.VoiceModeKey]?.Trim().ToLowerInvariant() is { Length: > 0 } mode ? mode : DemoVoiceMode.Ok;

    private static async Task<IResult> SpeakAsync(HttpRequest request, IConfiguration configuration, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        try
        {
            using var body = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
            var root = body.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !HasText(root, InputField)
                || !HasText(root, LanguageField)
                || !root.TryGetProperty(VoiceField, out var voice)
                || voice.ValueKind != JsonValueKind.String
                || !SpeechVoiceIds.All.Contains(voice.GetString(), StringComparer.Ordinal))
            {
                return Results.BadRequest();
            }
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        switch (VoiceMode(configuration))
        {
            case DemoVoiceMode.Busy:
                request.HttpContext.Response.Headers.RetryAfter = DemoVoiceMode.BusyRetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            case DemoVoiceMode.Missing:
                return Results.Json(new { error = new { code = ModelNotInstalledCode } }, statusCode: StatusCodes.Status503ServiceUnavailable);
            default:
                return Results.File(DemoWav.Create(), WavMediaType);
        }
    }

    private static bool HasText(JsonElement root, string field) =>
        root.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString());

    private static async ValueTask<object?> RefuseBrowserCalls(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        context.HttpContext.Request.Headers.ContainsKey(HeaderNames.Origin)
            ? Results.StatusCode(StatusCodes.Status403Forbidden)
            : await next(context);
}
