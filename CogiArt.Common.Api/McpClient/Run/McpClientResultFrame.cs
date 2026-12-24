// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Mcp.Tools;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The untrusted frame around a remote tool's content, in this key order so a cut only shortens the data:
/// <c>{"untrustedExternalContent": true, "notice", "source": {"connection", "tool"}, "isError", "truncated", "data": [...]}</c>.
/// <c>data</c> holds each text block (control and format characters removed except line breaks and tabs) and the structured content
/// (its strings cleaned the same way) when present; an image, audio, resource or resource-link block becomes <c>{"omitted": type}</c> and
/// is never fetched. The data is cut at <c>McpClient.MaxResultChars</c> characters.
/// </summary>
public static class McpClientResultFrame
{
    public const string SourceKey = "source";
    public const string ConnectionKey = "connection";
    public const string ToolKey = "tool";
    public const string IsErrorKey = "isError";
    public const string TruncatedKey = "truncated";
    public const string OmittedKey = "omitted";
    public const string StructuredKey = "structuredContent";

    /// <param name="result">The server's result</param>
    /// <param name="connectionName">The connection's label</param>
    /// <param name="toolName">The tool's name</param>
    /// <param name="notice">The app's notice</param>
    /// <param name="maxChars">The most characters of data</param>
    public static JsonObject Build(CallToolResult result, string connectionName, string toolName, string notice, int maxChars)
    {
        var data = new JsonArray();
        var left = maxChars;
        // Another server can answer with no content at all, or with empty entries in it.
        var truncated = result.Content is null;
        foreach (var block in result.Content ?? [])
        {
            if (block is null)
            {
                truncated = true;
                continue;
            }

            if (block is TextContentBlock text)
            {
                var full = Clean(text.Text);
                var clean = TextSanitizer.Clean(full, left, allowLineBreaks: true);
                truncated |= clean.Length < full.Length;
                left -= clean.Length;
                if (clean.Length > 0)
                {
                    data.Add(clean);
                }
            }
            else
            {
                data.Add(new JsonObject { [OmittedKey] = block.Type });
            }
        }

        if (result.StructuredContent is { } structured && structured.ValueKind != JsonValueKind.Undefined)
        {
            if (TryCleanStructured(structured, out var node) && (node?.ToJsonString().Length ?? 0) <= left)
            {
                data.Add(new JsonObject { [StructuredKey] = node });
            }
            else
            {
                truncated = true;
            }
        }

        return new JsonObject
        {
            [McpUntrustedFrame.FlagKey] = true,
            [McpUntrustedFrame.NoticeKey] = notice,
            [SourceKey] = new JsonObject { [ConnectionKey] = connectionName, [ToolKey] = toolName },
            [IsErrorKey] = result.IsError == true,
            [TruncatedKey] = truncated,
            [McpUntrustedFrame.DataKey] = data,
        };
    }

    private static string Clean(string? text)
    {
        var visible = TextSanitizer.RemoveFormatCharacters(text);
        return TextSanitizer.Clean(visible, visible.Length, allowLineBreaks: true);
    }

    /// <summary>False when the content cannot be read (a double key, half a surrogate pair); it is then left out as too long content is.</summary>
    private static bool TryCleanStructured(JsonElement structured, out JsonNode? node)
    {
        try
        {
            node = CleanNode(JsonNode.Parse(structured.GetRawText()));
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or JsonException or InvalidOperationException or FormatException)
        {
            node = null;
            return false;
        }
    }

    private static JsonNode? CleanNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject value:
                var cleaned = new JsonObject();
                foreach (var pair in value.ToList())
                {
                    cleaned[Clean(pair.Key)] = CleanNode(pair.Value?.DeepClone());
                }

                return cleaned;
            case JsonArray items:
                return new JsonArray(items.Select(item => CleanNode(item?.DeepClone())).ToArray());
            case JsonValue leaf when leaf.GetValueKind() == JsonValueKind.String:
                return JsonValue.Create(Clean(leaf.GetValue<string>()));
            default:
                return node?.DeepClone();
        }
    }
}
