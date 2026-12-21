// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Common.Demo.Api.DemoMcp;

/// <summary>
/// Demo MCP tool <c>demo_list_notes</c>: lists the demo's notes. Read-only.
/// </summary>
/// <param name="notes">The demo's notes</param>
public sealed class DemoListNotesTool(DemoNotes notes) : IKcMcpTool
{
    public const string Name = "demo_list_notes";
    private const string Schema = "{\"type\":\"object\",\"properties\":{}}";
    private const string IdKey = "id";
    private const string TextKey = "text";

    public McpToolDescriptor Descriptor { get; } = new(
        Name,
        "Lists the notes of the demo with their number and text.",
        JsonDocument.Parse(Schema).RootElement.Clone(),
        new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

    public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
        Task.FromResult(McpToolResult.Ok(new JsonArray(
            notes.All().Select(note => (JsonNode)new JsonObject { [IdKey] = note.Id, [TextKey] = note.Text }).ToArray())));
}
