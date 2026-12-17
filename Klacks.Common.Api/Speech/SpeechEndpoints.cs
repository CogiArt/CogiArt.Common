// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Http;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Status;
using Klacks.Common.Api.Speech.Stt;
using Klacks.Common.Api.Speech.Transcription;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Common.Api.Speech;

/// <summary>
/// Maps the speech area. <c>GET settings</c> answers the settings that apply (never an address or a key); <c>PUT settings</c> takes a
/// JSON body of at most <see cref="SpeechFieldLimits.MaxSettingsBodyBytes"/> bytes (413 over it, before it is read when the length
/// says so, and never read beyond it; 415 for another content type), answers 204, or 400 with the problem-details key of the field
/// that broke a rule (<c>Engine</c>, <c>ReplyVoice</c>, <c>RecognitionModel</c>, or the JSON path of a value that cannot be read) and a
/// fixed text that never repeats the body; <c>GET status</c> says whether speech input can be used now; <c>POST transcribe</c> reads the
/// raw body (never bound as a form): the query language first (400 with the key <c>Language</c> outside
/// <see cref="SpeechRules.Languages"/>), then the content type (<c>audio/wav</c> only, otherwise 415), then the size (413 over
/// <see cref="SpeechRules.MaxAudioBytes"/>, before it is read when the length says so, and never read beyond it), then the header
/// (400 unless <see cref="WavHeaderRule"/> accepts it); it answers the text, the text before the cleanup when that changed it, and
/// the correction outcome, or the kind of failure: 409 while speech cannot be used yet, 429 with <c>Retry-After</c> when the service is
/// busy, 502 otherwise; never the service's words. <c>GET glossary</c> answers the app's built-in names (read only) and the owner's
/// entries; <c>POST glossary</c> adds an entry (201 with the stored entry, no location), <c>PUT glossary/{id}</c> changes one (204) and
/// <c>DELETE glossary/{id}</c> removes one (204): a write body follows the rules of <c>PUT settings</c> with the limit
/// <see cref="SpeechGlossaryLimits.MaxBodyBytes"/>, a refused entry is a 400 with the key <c>Term</c> or <c>Mishearings</c>, a full
/// list a 409 and an unknown id a 404 (both as problem details without a text). Enums are read and written with
/// the app's JSON options (the app registers <c>JsonStringEnumConverter</c>). The library sets no policy: the app's callback attaches
/// its own to each endpoint by its <see cref="KcEndpointKind"/>.
/// </summary>
public static class SpeechEndpoints
{
    public static IEndpointRouteBuilder MapKlacksCommonSpeech(
        this IEndpointRouteBuilder routes,
        Action<IEndpointConventionBuilder, KcEndpointKind> configure)
    {
        configure(
            routes.MapGet(SpeechRoutes.Settings, (SpeechSettingsService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(SpeechRoutes.Settings, UpdateSettingsAsync)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes)),
            KcEndpointKind.Write);

        configure(
            routes.MapPost(SpeechRoutes.Transcribe, TranscribeAsync)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechRules.MaxAudioBytes)),
            KcEndpointKind.Write);

        configure(
            routes.MapGet(SpeechRoutes.Status, (SpeechStatusService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)),
            KcEndpointKind.Read);

        configure(
            routes.MapGet(SpeechRoutes.Glossary, (SpeechGlossaryService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)),
            KcEndpointKind.Read);

        configure(
            routes.MapPost(SpeechRoutes.Glossary, AddGlossaryEntryAsync)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechGlossaryLimits.MaxBodyBytes)),
            KcEndpointKind.Write);

        configure(
            routes.MapPut(SpeechRoutes.GlossaryEntry, UpdateGlossaryEntryAsync)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechGlossaryLimits.MaxBodyBytes)),
            KcEndpointKind.Destructive);

        configure(
            routes.MapDelete(SpeechRoutes.GlossaryEntry, DeleteGlossaryEntryAsync),
            KcEndpointKind.Destructive);

        return routes;
    }

    private static async Task<IResult> UpdateSettingsAsync(
        HttpRequest request, SpeechSettingsService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpeechSettingsInput>(
            request, SpeechFieldLimits.MaxSettingsBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        return await service.UpdateAsync(input, cancellationToken) switch
        {
            UpdateSpeechSettingsResult.Updated => Results.NoContent(),
            UpdateSpeechSettingsResult.RecognitionModelNotAllowed =>
                Refused(SpeechErrorTexts.RecognitionModelKey, SpeechErrorTexts.RecognitionModelNotAllowed),
            _ => Refused(SpeechErrorTexts.ReplyVoiceKey, SpeechErrorTexts.ReplyVoiceNotAllowed),
        };
    }

    private static async Task<IResult> AddGlossaryEntryAsync(
        HttpRequest request, SpeechGlossaryService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpeechGlossaryEntryInput>(
            request, SpeechGlossaryLimits.MaxBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var result = await service.AddAsync(input, cancellationToken);
        return result.Outcome == SpeechGlossaryWriteOutcome.Saved
            ? Results.Json(result.Entry, json.Value.SerializerOptions, statusCode: StatusCodes.Status201Created)
            : GlossaryRefused(result.Outcome);
    }

    private static async Task<IResult> UpdateGlossaryEntryAsync(
        Guid id, HttpRequest request, SpeechGlossaryService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpeechGlossaryEntryInput>(
            request, SpeechGlossaryLimits.MaxBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var result = await service.UpdateAsync(id, input, cancellationToken);
        return result.Outcome == SpeechGlossaryWriteOutcome.Saved ? Results.NoContent() : GlossaryRefused(result.Outcome);
    }

    private static async Task<IResult> DeleteGlossaryEntryAsync(Guid id, SpeechGlossaryService service, CancellationToken cancellationToken) =>
        await service.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.Problem(statusCode: StatusCodes.Status404NotFound);

    private static IResult GlossaryRefused(SpeechGlossaryWriteOutcome outcome) => outcome switch
    {
        SpeechGlossaryWriteOutcome.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound),
        SpeechGlossaryWriteOutcome.LimitReached => Results.Problem(statusCode: StatusCodes.Status409Conflict),
        SpeechGlossaryWriteOutcome.TermTaken => Refused(SpeechGlossaryErrorTexts.TermKey, SpeechGlossaryErrorTexts.TermTaken),
        SpeechGlossaryWriteOutcome.MishearingNotValid =>
            Refused(SpeechGlossaryErrorTexts.MishearingsKey, SpeechGlossaryErrorTexts.MishearingNotValid),
        _ => Refused(SpeechGlossaryErrorTexts.TermKey, SpeechGlossaryErrorTexts.TermNotValid),
    };

    private static async Task<(TInput? Input, IResult? Refusal)> ReadJsonBodyAsync<TInput>(
        HttpRequest request, int maxBytes, JsonOptions json, CancellationToken cancellationToken)
        where TInput : class
    {
        if (!request.HasJsonContentType())
        {
            return (null, Results.StatusCode(StatusCodes.Status415UnsupportedMediaType));
        }

        if (request.ContentLength > maxBytes)
        {
            return (null, Results.StatusCode(StatusCodes.Status413PayloadTooLarge));
        }

        var body = await BoundedBodyReader.ReadAsync(request.Body, maxBytes, cancellationToken);
        if (body is null)
        {
            return (null, Results.StatusCode(StatusCodes.Status413PayloadTooLarge));
        }

        TInput? input;
        try
        {
            input = JsonSerializer.Deserialize<TInput>(body, json.SerializerOptions);
        }
        catch (JsonException exception)
        {
            return (null, Refused(exception.Path ?? SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid));
        }

        if (input is null)
        {
            return (null, Refused(SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid));
        }

        var failures = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), failures, validateAllProperties: true))
        {
            return (null, Results.ValidationProblem(failures
                .SelectMany(failure => failure.MemberNames.Select(member => (member, failure.ErrorMessage ?? SpeechErrorTexts.BodyNotValid)))
                .GroupBy(pair => pair.member, pair => pair.Item2)
                .ToDictionary(group => group.Key, group => group.ToArray())));
        }

        return (input, null);
    }

    private static async Task<IResult> TranscribeAsync(
        HttpRequest request, SpeechTranscriptionService service, CancellationToken cancellationToken)
    {
        var query = new SpeechTranscribeQuery { Language = request.Query[SpeechRules.LanguageQueryKey].ToString() };
        var failures = new List<ValidationResult>();
        if (!Validator.TryValidateObject(query, new ValidationContext(query), failures, validateAllProperties: true))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(SpeechTranscribeQuery.Language)] = [.. failures.Select(failure => failure.ErrorMessage ?? SpeechErrorTexts.BodyNotValid)],
            });
        }

        if (!IsWavContentType(request.ContentType))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (request.ContentLength > SpeechRules.MaxAudioBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var wav = await BoundedBodyReader.ReadAsync(request.Body, SpeechRules.MaxAudioBytes, cancellationToken);
        if (wav is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        if (!WavHeaderRule.IsPcmMono16Bit(wav))
        {
            return Results.BadRequest();
        }

        var correct = bool.TryParse(request.Query[SpeechRules.CorrectQueryKey].ToString(), out var asked) && asked;
        var result = await service.TranscribeAsync(wav, query.Language, correct, cancellationToken);
        return Answer(request.HttpContext.Response, result);
    }

    private static bool IsWavContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, SpeechRules.WavMediaType, StringComparison.OrdinalIgnoreCase);

    private static IResult Answer(HttpResponse response, SpeechTranscriptionResult result)
    {
        if (result.Failure is not { } failure)
        {
            return Results.Ok(new SpeechTranscription(
                result.Text ?? string.Empty, result.BeforeCleanup, result.Correction ?? SpeechCorrectionOutcomes.Skipped));
        }

        var body = new SpeechFailure(failure);
        switch (failure)
        {
            case SpeechFailureKind.NotConfigured:
            case SpeechFailureKind.VoiceNotInstalled:
            case SpeechFailureKind.ModelsInstalling:
            case SpeechFailureKind.ModelsInstallRetrying:
            case SpeechFailureKind.CloudKeyMissing:
                return Results.Conflict(body);
            case SpeechFailureKind.Busy:
                if (result.RetryAfterSeconds is { } seconds)
                {
                    response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }

                return Results.Json(body, statusCode: StatusCodes.Status429TooManyRequests);
            default:
                return Results.Json(body, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static IResult Refused(string key, string text) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [text] });
}
