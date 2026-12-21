// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Common.Demo.Api.DemoMcp;

/// <summary>
/// Demo MCP tool <c>demo_delete_note</c>: deletes one note by its number. Destructive; refuses with <c>not_found</c> or
/// <c>invalid_id</c>.
/// </summary>
/// <param name="notes">The demo's notes</param>
public sealed class DemoDeleteNoteTool(DemoNotes notes) : IKcMcpTool
{
    public const string Name = "demo_delete_note";
    private const string Schema =
        "{\"type\":\"object\",\"properties\":{\"id\":{\"type\":\"integer\",\"description\":\"The note's number\"}},\"required\":[\"id\"]}";
    private const string IdKey = "id";
    private const string DeletedKey = "deleted";
    private const string NotFound = "not_found";
    private const string InvalidId = "invalid_id";

    public McpToolDescriptor Descriptor { get; } = new(
        Name,
        "Deletes one note of the demo by its number. The note cannot be restored.",
        JsonDocument.Parse(Schema).RootElement.Clone(),
        new McpToolHints(ReadOnly: false, Destructive: true, Idempotent: true, OpenWorld: false));

    public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken)
    {
        if (!call.Arguments.TryGetValue(IdKey, out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var number))
        {
            return Task.FromResult(McpToolResult.Refused(InvalidId));
        }

        return Task.FromResult(notes.Delete(number)
            ? McpToolResult.Ok(new JsonObject { [DeletedKey] = number })
            : McpToolResult.Refused(NotFound));
    }
}
