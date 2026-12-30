// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Mime;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Speech.Voice;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Speech;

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
/// the correction outcome, or the kind of failure: 409 while speech cannot be used yet or when the query <c>localOnly=true</c> meets a
/// chosen cloud model, 429 with <c>Retry-After</c> when the service is
/// busy, 502 otherwise; never the service's words. <c>GET glossary</c> answers the app's built-in names (read only) and the owner's
/// entries; <c>POST glossary</c> adds an entry (201 with the stored entry, no location), <c>PUT glossary/{id}</c> changes one (204) and
/// <c>DELETE glossary/{id}</c> removes one (204): a write body follows the rules of <c>PUT settings</c> with the limit
/// <see cref="SpeechGlossaryLimits.MaxBodyBytes"/>, a refused entry is a 400 with the key <c>Term</c> or <c>Mishearings</c>, a full
/// list a 409 and an unknown id a 404 (both as problem details without a text). <c>POST synthesize</c> reads the raw JSON body
/// <c>{ text, language }</c> itself: the content type first (<c>application/json</c> only, otherwise 415), then the size (413 over
/// <see cref="SpeechSynthesisRules.MaxBodyBytes"/>, before it is read when the length says so, and never read beyond it), then the
/// JSON (400 with the key <c>$</c> when it cannot be read), then the fields (400 with the key <c>Text</c> or <c>Language</c>), then the
/// prepared text (400 with the key <c>Text</c> when it is too long once prepared); it answers <c>audio/wav</c>, 204 when nothing is
/// speakable, or the kind of failure like the transcription. <c>GET voice</c> says whether the voice is ready and what the owner chose.
/// Enums are read and written with
/// the app's JSON options (the app registers <c>JsonStringEnumConverter</c>). The library sets no policy: the app's callback attaches
/// its own to each endpoint by its <see cref="KcEndpointKind"/>. It maps only when the speech area is on
/// (<see cref="KcSpeechOptions.Enabled"/>), else it stops with <see cref="KcSpeechOptions.AreaNotEnabledMessage"/>. With
/// <see cref="KcSpeechOptions.SettingsOnly"/> the transcription, synthesis and model installation routes are not mapped. <c>POST models/install</c>
/// takes <c>{ modelIds }</c>, only ids the status shows as missing (400 with the key <c>ModelIds</c> otherwise, 409 while speech is off or
/// without a local service) and answers 202; a session opened with a recovery code is refused, and while the owner signs in at the
/// house the proof is given there.
/// </summary>
public static class SpeechEndpoints
{
    private static readonly JsonSerializerOptions SynthesisInputJson = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapCogiArtCommonSpeech(
        this IEndpointRouteBuilder routes,
        Action<IEndpointConventionBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        var speech = routes.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech;
        if (!speech.Enabled)
        {
            throw new InvalidOperationException(KcSpeechOptions.AreaNotEnabledMessage);
        }

        configure(
            routes.MapGet(SpeechRoutes.Settings, (SpeechSettingsService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(SpeechRoutes.Settings, UpdateSettingsAsync).AllowPasskeyProof().WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        var consent = routes.MapPost(SpeechRoutes.CloudConsent, async (
                SpeechCloudQuestion answer, HttpContext http, SharedSpeechConsentService service,
                CancellationToken cancellationToken) =>
            {
                if (!await service.ConsentAsync(answer, cancellationToken))
                {
                    return Results.Conflict();
                }

                await CloudConsentLog.RecordAsync(http);
                Log(http).LogInformation("Cloud use agreed: {Kind} at {Host}", answer.Kind, answer.Host);
                return Results.NoContent();
            })
            .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes));
        configure(consent, KcEndpointKind.Write);
        // After the app's own rules, so a request they refuse never asks for a proof.
        consent.ProvenWhereSignedIn().AllowPasskeyProof();

        configure(
            // Read here and not bound as a parameter: a filter of the app sees the body only while nothing has taken it before.
            routes.MapDelete(SpeechRoutes.CloudConsent, async (
                    HttpContext http, SharedSpeechConsentService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
                {
                    var (answer, refusal) = await ReadJsonBodyAsync<SpeechCloudQuestion>(
                        http.Request, SpeechFieldLimits.MaxSettingsBodyBytes, json.Value, cancellationToken);
                    if (answer is null)
                    {
                        return refusal!;
                    }

                    if (!await service.WithdrawAsync(answer, cancellationToken))
                    {
                        return Results.NotFound();
                    }

                    Log(http).LogInformation("Cloud use withdrawn: {Kind} at {Host}", answer.Kind, answer.Host);
                    return Results.NoContent();
                }).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes)),
            KcEndpointKind.Write);

        if (!speech.SettingsOnly)
        {
            configure(
                routes.MapPost(SpeechRoutes.Transcribe, TranscribeAsync).WithWriteKind(KcWriteKind.Ordinary)
                    .WithMetadata(new RequestSizeLimitAttribute(SpeechRules.MaxAudioBytes)).AllowRecoveryRestrictedSession(),
                KcEndpointKind.Write);

            // The owner's yes to a download: closed to a restricted session, and proven at the house.
            var install = routes.MapPost(SpeechRoutes.ModelsInstall, InstallModelsAsync)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes));
            configure(install, KcEndpointKind.Write);
            install.ProvenAtHouse();
        }

        configure(
            routes.MapGet(SpeechRoutes.Status, (SpeechStatusService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapGet(SpeechRoutes.Glossary, (SpeechGlossaryService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPost(SpeechRoutes.Glossary, AddGlossaryEntryAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechGlossaryLimits.MaxBodyBytes)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        configure(
            routes.MapPut(SpeechRoutes.GlossaryEntry, UpdateGlossaryEntryAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechGlossaryLimits.MaxBodyBytes)),
            KcEndpointKind.Destructive);

        configure(
            routes.MapDelete(SpeechRoutes.GlossaryEntry, DeleteGlossaryEntryAsync).WithWriteKind(KcWriteKind.Ordinary),
            KcEndpointKind.Destructive);

        if (!speech.SettingsOnly)
        {
            configure(
                routes.MapPost(SpeechRoutes.Synthesize, SynthesizeAsync).WithWriteKind(KcWriteKind.Ordinary)
                    .WithMetadata(new RequestSizeLimitAttribute(SpeechSynthesisRules.MaxBodyBytes)).AllowRecoveryRestrictedSession(),
                KcEndpointKind.Write);
        }

        configure(
            routes.MapGet(SpeechRoutes.Voice, (VoiceStatusService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(SpeechRoutes.SpokenReplies, SetSpokenRepliesAsync).WithWriteKind(KcWriteKind.Ordinary)
                .WithMetadata(new RequestSizeLimitAttribute(SpeechFieldLimits.MaxSettingsBodyBytes)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        return routes;
    }

    private static ILogger Log(HttpContext http) =>
        http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("CogiArt.Common.Api.Speech.CloudConsent");

    private static async Task<IResult> UpdateSettingsAsync(
        HttpRequest request, SpeechSettingsService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpeechSettingsInput>(
            request, SpeechFieldLimits.MaxSettingsBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var http = request.HttpContext;
        var mayAgree = await KcRecoveryRestriction.OfAsync(http) == KcSessionRestriction.None;
        var result = await service.UpdateAsync(input, mayAgree, !await KcFreshSignIn.AsksAsync(http), cancellationToken);
        if (result == UpdateSpeechSettingsResult.ProofNeeded)
        {
            if (await KcFreshSignIn.RefusalAsync(http) is { } unproven)
            {
                return unproven;
            }

            result = await service.UpdateAsync(input, mayAgree, true, cancellationToken);
        }

        if (result == UpdateSpeechSettingsResult.UpdatedAndCloudAgreed)
        {
            await CloudConsentLog.RecordAsync(http);
            Log(http).LogInformation("Cloud use agreed: {Kind} at {Host}", SpeechCloudKinds.Recognition, input.RecognitionHost);
        }

        return result switch
        {
            UpdateSpeechSettingsResult.Updated or UpdateSpeechSettingsResult.UpdatedAndCloudAgreed => Results.NoContent(),
            UpdateSpeechSettingsResult.CloudHostChanged => Results.Problem(
                statusCode: StatusCodes.Status409Conflict, title: SpeechErrorTexts.CloudHostChangedTitle),
            UpdateSpeechSettingsResult.CloudConsentRestricted => RecoveryRefused(http),
            UpdateSpeechSettingsResult.ManagedElsewhere => Results.Problem(
                statusCode: StatusCodes.Status409Conflict, title: SpeechErrorTexts.ManagedElsewhereTitle),
            UpdateSpeechSettingsResult.RecognitionModelNotAllowed =>
                Refused(SpeechErrorTexts.RecognitionModelKey, SpeechErrorTexts.RecognitionModelNotAllowed),
            _ => Refused(SpeechErrorTexts.ReplyVoiceKey, SpeechErrorTexts.ReplyVoiceNotAllowed),
        };
    }

    private static IResult RecoveryRefused(HttpContext http)
    {
        http.Response.Headers[KcRecoveryRestriction.HeaderName] = KcRecoveryRestriction.HeaderValue;
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> InstallModelsAsync(
        HttpRequest request, SpeechModelInstallRequestService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpeechModelInstallInput>(
            request, SpeechFieldLimits.MaxSettingsBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        return await service.RequestAsync(input.ModelIds, cancellationToken) switch
        {
            SpeechModelInstallRequestResult.Accepted => Results.Accepted(),
            SpeechModelInstallRequestResult.NotAvailable => Results.Problem(statusCode: StatusCodes.Status409Conflict),
            _ => Refused(SpeechErrorTexts.ModelIdsKey, SpeechErrorTexts.ModelIdsNotOffered),
        };
    }

    private static async Task<IResult> SetSpokenRepliesAsync(
        HttpRequest request, SpeechVoiceSettingsService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await ReadJsonBodyAsync<SpokenRepliesInput>(
            request, SpeechFieldLimits.MaxSettingsBodyBytes, json.Value, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        await service.SetSpokenRepliesAsync(input.SpokenReplies!.Value, cancellationToken);
        return Results.NoContent();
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

    private static Task<(TInput? Input, IResult? Refusal)> ReadJsonBodyAsync<TInput>(
        HttpRequest request, int maxBytes, JsonOptions json, CancellationToken cancellationToken)
        where TInput : class =>
        JsonRequestBody.ReadAsync<TInput>(
            request, maxBytes, json.SerializerOptions, SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid, cancellationToken);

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

        var result = await service.TranscribeAsync(
            wav, query.Language, IsAsked(request, SpeechRules.CorrectQueryKey), IsAsked(request, SpeechRules.LocalOnlyQueryKey), cancellationToken);
        return Answer(request.HttpContext.Response, result);
    }

    private static async Task<IResult> SynthesizeAsync(
        HttpRequest request, SpeechSynthesisService service, CancellationToken cancellationToken)
    {
        if (!IsJsonContentType(request.ContentType))
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (request.ContentLength > SpeechSynthesisRules.MaxBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var body = await BoundedBodyReader.ReadAsync(request.Body, SpeechSynthesisRules.MaxBodyBytes, cancellationToken);
        if (body is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var input = ReadSynthesisInput(body);
        if (input is null)
        {
            return Refused(SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid);
        }

        var failures = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), failures, validateAllProperties: true))
        {
            return ValidationRefusal(failures);
        }

        var result = await service.SynthesizeAsync(input.Text, input.Language, cancellationToken);
        if (result.TextTooLong)
        {
            return Refused(SpeechErrorTexts.TextKey, SpeechErrorTexts.TextTooLong);
        }

        if (result.Failure is { } failure)
        {
            return FailureAnswer(request.HttpContext.Response, failure, result.RetryAfterSeconds);
        }

        return result.Wav is { } wav ? Results.File(wav, SpeechRules.WavMediaType) : Results.NoContent();
    }

    private static SpeechSynthesisInput? ReadSynthesisInput(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<SpeechSynthesisInput>(body, SynthesisInputJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsJsonContentType(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && string.Equals(parsed.MediaType.Value, MediaTypeNames.Application.Json, StringComparison.OrdinalIgnoreCase);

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

        return FailureAnswer(response, failure, result.RetryAfterSeconds);
    }

    private static bool IsAsked(HttpRequest request, string key) =>
        bool.TryParse(request.Query[key].ToString(), out var asked) && asked;

    private static IResult FailureAnswer(HttpResponse response, SpeechFailureKind failure, int? retryAfterSeconds)
    {
        var body = new SpeechFailure(failure);
        switch (failure)
        {
            case SpeechFailureKind.NotConfigured:
            case SpeechFailureKind.VoiceNotInstalled:
            case SpeechFailureKind.ModelsInstalling:
            case SpeechFailureKind.ModelsInstallRetrying:
            case SpeechFailureKind.ModelsInstallNeedsAdminKey:
            case SpeechFailureKind.ModelsInstallRefused:
            case SpeechFailureKind.ModelsNotInstalled:
            case SpeechFailureKind.CloudKeyMissing:
            case SpeechFailureKind.NoLocalService:
            case SpeechFailureKind.LocalOnly:
                return Results.Conflict(body);
            case SpeechFailureKind.Busy:
                if (retryAfterSeconds is { } seconds)
                {
                    response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }

                return Results.Json(body, statusCode: StatusCodes.Status429TooManyRequests);
            default:
                return Results.Json(body, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static IResult ValidationRefusal(IEnumerable<ValidationResult> failures) =>
        JsonRequestBody.ValidationRefusal(failures, SpeechErrorTexts.BodyNotValid);

    private static IResult Refused(string key, string text) => JsonRequestBody.Refused(key, text);
}
