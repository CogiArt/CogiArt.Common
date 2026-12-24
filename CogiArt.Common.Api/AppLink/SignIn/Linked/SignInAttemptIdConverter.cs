// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The id of an attempt between the linked app's page and its server. Written as the request names it (32 lower-case hex digits), because
/// the page gets it back in the address of the return page in that form. Read in that form and with hyphens, which pages of earlier
/// versions hold. Everything else is read as the empty id, which no attempt has, so that it is answered like an unknown attempt.
/// </summary>
internal sealed class SignInAttemptIdConverter : JsonConverter<Guid>
{
    private const string PlainFormat = "N";
    private const string HyphenFormat = "D";

    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return Guid.Empty;
        }

        var text = reader.GetString();
        return Exact(text, PlainFormat) ?? Exact(text, HyphenFormat) ?? Guid.Empty;
    }

    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(PlainFormat, CultureInfo.InvariantCulture));

    // The parser alone would also take blanks around the text and capitals.
    private static Guid? Exact(string? text, string format) =>
        Guid.TryParseExact(text, format, out var id) && string.Equals(id.ToString(format, CultureInfo.InvariantCulture), text, StringComparison.Ordinal)
            ? id
            : null;
}
