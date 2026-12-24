// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// Reads the id of a job that still runs from a framed result. Only a well-formed GUID is taken: nothing else of the other app's text
/// can ever be sent back as an argument.
/// </summary>
internal static class McpClientJobReader
{
    internal static Guid? Working(JsonObject frame) =>
        frame[McpUntrustedFrame.DataKey] is JsonArray items ? items.Select(Read).FirstOrDefault(id => id is not null) : null;

    /// <summary>The other app's text can be JSON that only fails when it is read (a double key, half a surrogate pair): it names no job.</summary>
    private static Guid? Read(JsonNode? item)
    {
        try
        {
            return Of(Parse(item));
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static JsonObject? Parse(JsonNode? item)
    {
        if (item is JsonObject value)
        {
            return value;
        }

        if (item is not JsonValue text || text.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        return JsonNode.Parse(text.GetValue<string>()) as JsonObject;
    }

    private static Guid? Of(JsonObject? answer)
    {
        var body = answer?[McpClientResultFrame.StructuredKey] as JsonObject ?? answer;
        var status = body?[McpUntrustedFrame.DataKey] as JsonObject ?? body;
        return status?[McpClientJobProtocol.StatusKey] is JsonValue state && state.GetValueKind() == JsonValueKind.String
            && state.GetValue<string>() == McpClientJobProtocol.StatusWorking
            && status[McpClientJobProtocol.JobIdKey] is JsonValue id && id.GetValueKind() == JsonValueKind.String
            && Guid.TryParseExact(id.GetValue<string>(), "D", out var jobId)
                ? jobId
                : null;
    }
}
