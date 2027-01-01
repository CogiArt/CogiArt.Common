// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The fingerprint of a listed tool: the lower-hex SHA-256 of the canonical JSON (<see cref="McpClientCanonicalJson"/>) of its name,
/// title, description, input and output schema and its four hints, as received (before any cleaning); a hint that was not sent is null,
/// which differs from false. A change of any of these is a change of the tool; the server's version alone is not.
/// </summary>
public static class McpClientToolFingerprint
{
    private const string NameKey = "name";
    private const string TitleKey = "title";
    private const string DescriptionKey = "description";
    private const string InputSchemaKey = "inputSchema";
    private const string OutputSchemaKey = "outputSchema";
    private const string AnnotationsKey = "annotations";
    private const string ReadOnlyKey = "readOnlyHint";
    private const string DestructiveKey = "destructiveHint";
    private const string IdempotentKey = "idempotentHint";
    private const string OpenWorldKey = "openWorldHint";

    /// <param name="tool">The tool as the server listed it</param>
    public static string Of(Tool tool) => Of(tool, tool.Description);

    /// <summary>The fingerprint the tool would have with another description and everything else as listed.</summary>
    /// <param name="tool">The tool as the server listed it</param>
    /// <param name="description">The description that stands in for the listed one</param>
    public static string Of(Tool tool, string? description)
    {
        var shape = new JsonObject
        {
            [NameKey] = tool.Name,
            [TitleKey] = tool.Title,
            [DescriptionKey] = description,
            [InputSchemaKey] = Node(tool.InputSchema),
            [OutputSchemaKey] = tool.OutputSchema is { } output ? Node(output) : null,
            [AnnotationsKey] = new JsonObject
            {
                [ReadOnlyKey] = tool.Annotations?.ReadOnlyHint,
                [DestructiveKey] = tool.Annotations?.DestructiveHint,
                [IdempotentKey] = tool.Annotations?.IdempotentHint,
                [OpenWorldKey] = tool.Annotations?.OpenWorldHint,
            },
        };
        return Convert.ToHexStringLower(SHA256.HashData(McpClientCanonicalJson.Bytes(shape)));
    }

    private static JsonNode? Node(JsonElement element) =>
        element.ValueKind == JsonValueKind.Undefined ? null : JsonNode.Parse(element.GetRawText());
}
