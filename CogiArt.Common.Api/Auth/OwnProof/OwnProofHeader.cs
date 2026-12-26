// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>
/// Reads the proof of a request: exactly one <c>Authorization</c> header of at most <see cref="OwnProofTexts.MaxHeaderLength"/>
/// characters, the scheme <see cref="OwnProofTexts.Scheme"/> and the base64url of <c>{"password","code"}</c> or
/// <c>{"passkey"}</c>. Nothing is logged.
/// </summary>
internal static class OwnProofHeader
{
    private const char Space = ' ';

    private const int HeaderParts = 2;

    /// <returns>Whether the request tries a proof at all, and what it carries (null when it cannot be read)</returns>
    internal static (bool Present, OwnProofPayload? Payload) Read(HttpRequest request)
    {
        var values = request.Headers[HeaderNames.Authorization];
        if (!values.Any(value => value?.StartsWith(OwnProofTexts.Scheme, StringComparison.OrdinalIgnoreCase) == true))
        {
            return (false, null);
        }

        return (true, values.Count == 1 ? Parse(values[0]!) : null);
    }

    private static OwnProofPayload? Parse(string value)
    {
        if (value.Length > OwnProofTexts.MaxHeaderLength)
        {
            return null;
        }

        var parts = value.Split(Space, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != HeaderParts || !string.Equals(parts[0], OwnProofTexts.Scheme, StringComparison.OrdinalIgnoreCase)
            || !Base64Url.IsValid(parts[1]))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<OwnProofPayload>(Base64Url.DecodeFromChars(parts[1]), JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
