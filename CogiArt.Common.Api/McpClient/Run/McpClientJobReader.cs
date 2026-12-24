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
        frame[McpUntrustedFrame.DataKey] is JsonArray items ? items.Select(item => Of(Parse(item))).FirstOrDefault(id => id is not null) : null;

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

        try
        {
            return JsonNode.Parse(text.GetValue<string>()) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Guid? Of(JsonObject? answer)
    {
        var status = answer?[McpUntrustedFrame.DataKey] as JsonObject ?? answer;
        return status?[McpClientJobProtocol.StatusKey] is JsonValue state && state.GetValueKind() == JsonValueKind.String
            && state.GetValue<string>() == McpClientJobProtocol.StatusWorking
            && status[McpClientJobProtocol.JobIdKey] is JsonValue id && id.GetValueKind() == JsonValueKind.String
            && Guid.TryParseExact(id.GetValue<string>(), "D", out var jobId)
                ? jobId
                : null;
    }
}
