// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// Says whether a tool takes no input at all: its schema is an object without properties that allows no others. A schema with any other
/// keyword, a doubled one, or one that cannot be read counts as taking input.
/// </summary>
internal static class McpClientToolInput
{
    private const string TypeKey = "type";
    private const string ObjectType = "object";
    private const string PropertiesKey = "properties";
    private const string RequiredKey = "required";
    private const string AdditionalPropertiesKey = "additionalProperties";

    /// <param name="inputSchema">The JSON schema the owner accepted for the tool</param>
    internal static bool TakesNone(string? inputSchema)
    {
        if (string.IsNullOrWhiteSpace(inputSchema))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(inputSchema);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var keywords = document.RootElement.EnumerateObject().ToList();
            return keywords.All(SaysNothingIsTaken)
                && keywords.DistinctBy(keyword => keyword.Name).Count() == keywords.Count
                && keywords.Any(keyword => keyword.NameEquals(TypeKey))
                && keywords.Any(keyword => keyword.NameEquals(AdditionalPropertiesKey));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool SaysNothingIsTaken(JsonProperty keyword) => keyword.Name switch
    {
        TypeKey => keyword.Value.ValueKind == JsonValueKind.String && keyword.Value.ValueEquals(ObjectType),
        PropertiesKey => keyword.Value.ValueKind == JsonValueKind.Object && !keyword.Value.EnumerateObject().Any(),
        RequiredKey => keyword.Value.ValueKind == JsonValueKind.Array && keyword.Value.GetArrayLength() == 0,
        AdditionalPropertiesKey => keyword.Value.ValueKind == JsonValueKind.False,
        _ => false,
    };
}
