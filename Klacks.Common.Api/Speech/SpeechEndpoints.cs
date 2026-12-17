// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Http;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Status;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Common.Api.Speech;

/// <summary>
/// Maps the speech area. <c>GET settings</c> answers the settings that apply (never an address or a key); <c>PUT settings</c> takes a
/// JSON body of at most <see cref="SpeechFieldLimits.MaxSettingsBodyBytes"/> bytes (413 over it, before it is read when the length
/// says so, and never read beyond it; 415 for another content type), answers 204, or 400 with the problem-details key of the field
/// that broke a rule (<c>Engine</c>, <c>ReplyVoice</c>, <c>RecognitionModel</c>, or the JSON path of a value that cannot be read) and a
/// fixed text that never repeats the body; <c>GET status</c> says whether speech input can be used now. Enums are read and written with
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
            routes.MapGet(SpeechRoutes.Status, (SpeechStatusService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)),
            KcEndpointKind.Read);

        return routes;
    }

    private static async Task<IResult> UpdateSettingsAsync(
        HttpRequest request, SpeechSettingsService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (request.ContentLength > SpeechFieldLimits.MaxSettingsBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var body = await BoundedBodyReader.ReadAsync(request.Body, SpeechFieldLimits.MaxSettingsBodyBytes, cancellationToken);
        if (body is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        SpeechSettingsInput? input;
        try
        {
            input = JsonSerializer.Deserialize<SpeechSettingsInput>(body, json.Value.SerializerOptions);
        }
        catch (JsonException exception)
        {
            return Refused(exception.Path ?? SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid);
        }

        if (input is null)
        {
            return Refused(SpeechErrorTexts.BodyKey, SpeechErrorTexts.BodyNotValid);
        }

        var failures = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), failures, validateAllProperties: true))
        {
            return Results.ValidationProblem(failures
                .SelectMany(failure => failure.MemberNames.Select(member => (member, failure.ErrorMessage ?? SpeechErrorTexts.BodyNotValid)))
                .GroupBy(pair => pair.member, pair => pair.Item2)
                .ToDictionary(group => group.Key, group => group.ToArray()));
        }

        return await service.UpdateAsync(input, cancellationToken) switch
        {
            UpdateSpeechSettingsResult.Updated => Results.NoContent(),
            UpdateSpeechSettingsResult.RecognitionModelNotAllowed =>
                Refused(SpeechErrorTexts.RecognitionModelKey, SpeechErrorTexts.RecognitionModelNotAllowed),
            _ => Refused(SpeechErrorTexts.ReplyVoiceKey, SpeechErrorTexts.ReplyVoiceNotAllowed),
        };
    }

    private static IResult Refused(string key, string text) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [text] });
}
