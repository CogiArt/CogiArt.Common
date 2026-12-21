// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Core.Http;

/// <summary>
/// Reads the JSON body of a library route itself: the content type first (<c>application/json</c> only, otherwise 415), then the size
/// (413 over the limit, before it is read when the length says so, and never read beyond it), then the JSON (400 with the JSON path of
/// a value that cannot be read, or the area's body key), then the validation attributes of the input (400 with the key of each field).
/// A refusal names the field and the rule only and never repeats the body.
/// </summary>
internal static class JsonRequestBody
{
    /// <param name="request">The request whose body is read</param>
    /// <param name="maxBytes">The largest body the route accepts</param>
    /// <param name="json">The app's JSON options (enums as strings)</param>
    /// <param name="bodyKey">The problem-details key of a body that cannot be read as a whole</param>
    /// <param name="bodyNotValid">The text of a body or a field that breaks a rule without its own text</param>
    /// <returns>The input, or the refusal to answer</returns>
    internal static async Task<(TInput? Input, IResult? Refusal)> ReadAsync<TInput>(
        HttpRequest request, int maxBytes, JsonSerializerOptions json, string bodyKey, string bodyNotValid, CancellationToken cancellationToken)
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
            input = JsonSerializer.Deserialize<TInput>(body, json);
        }
        catch (JsonException exception)
        {
            return (null, Refused(exception.Path ?? bodyKey, bodyNotValid));
        }

        if (input is null)
        {
            return (null, Refused(bodyKey, bodyNotValid));
        }

        var failures = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), failures, validateAllProperties: true))
        {
            return (null, ValidationRefusal(failures, bodyNotValid));
        }

        return (input, null);
    }

    /// <summary>A 400 with every failed field and its texts.</summary>
    /// <param name="failures">The validation failures</param>
    /// <param name="fallbackText">The text of a failure without its own</param>
    internal static IResult ValidationRefusal(IEnumerable<ValidationResult> failures, string fallbackText) =>
        Results.ValidationProblem(failures
            .SelectMany(failure => failure.MemberNames.Select(member => (member, failure.ErrorMessage ?? fallbackText)))
            .GroupBy(pair => pair.member, pair => pair.Item2)
            .ToDictionary(group => group.Key, group => group.ToArray()));

    /// <summary>A 400 with one field and one text.</summary>
    /// <param name="key">The problem-details key of the field</param>
    /// <param name="text">The fixed text of the rule</param>
    internal static IResult Refused(string key, string text) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [text] });
}
