// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The tools of the MCP tool tests: a read-only one that answers with the caller and an argument, a destructive one that refuses, one
/// that throws, one with a huge answer, a source of two tools and a source of a broken one, and broken ones for the start check.
/// </summary>
internal static class ProbeTools
{
    internal static readonly JsonElement ObjectSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement;
    internal const string SecretExceptionText = "secret-detail-4711";

    internal sealed class Echo : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_echo", "Echoes the caller.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
            Task.FromResult(McpToolResult.Ok(new JsonObject
            {
                ["owner"] = call.Caller.OwnerId,
                ["scope"] = call.Caller.Scope,
                ["text"] = call.Arguments.TryGetValue("text", out var text) ? text.GetString() : null,
            }));
    }

    internal sealed class Delete : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_delete", "Deletes nothing.", ObjectSchema, new McpToolHints(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true), ["work"]);

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
            Task.FromResult(McpToolResult.Refused("not_found"));
    }

    internal sealed class Throwing : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_throw", "Throws.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(SecretExceptionText);
    }

    internal sealed class Huge : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_huge", "Answers a lot.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
            Task.FromResult(McpToolResult.Ok(JsonValue.Create(new string('x', 70_000))));
    }

    internal sealed class Source : IKcMcpToolSource
    {
        public IReadOnlyList<IKcMcpTool> Tools { get; } = [new Named("probe_source_a"), new Named("probe_source_b")];
    }

    internal sealed class BrokenSource : IKcMcpToolSource
    {
        public IReadOnlyList<IKcMcpTool> Tools { get; } = [new Named("Probe-Bad")];
    }

    internal sealed class Named(string name) : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new(name, "A tool of a source.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) =>
            Task.FromResult(McpToolResult.Ok(new JsonObject { ["tool"] = Descriptor.Name }));
    }

    internal sealed class ReadOnlyAndDestructive : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_both", "Both.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: true, Idempotent: false, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    internal sealed class WithoutHints : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } = new("probe_nohints", "No hints.", ObjectSchema, null!);

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    internal sealed class UnscopedWrite : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_unscoped_write", "Writes without a scope.", ObjectSchema, new McpToolHints(ReadOnly: false, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    internal sealed class UndeclaredScope : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_undeclared_scope", "Names a scope the app does not declare.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false), ["private"]);

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    internal sealed class EmptyScopes : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("probe_empty_scopes", "Names no scope in a list.", ObjectSchema, new McpToolHints(ReadOnly: false, Destructive: false, Idempotent: true, OpenWorld: false), []);

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    internal sealed class BadName : IKcMcpTool
    {
        public McpToolDescriptor Descriptor { get; } =
            new("Probe-Bad", "Bad name.", ObjectSchema, new McpToolHints(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false));

        public Task<McpToolResult> CallAsync(McpToolCall call, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
