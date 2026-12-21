// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.McpClient.Tools;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The fingerprint of a tool: every field it covers changes it (name, title, description, input and output schema, each hint, a hint
/// that turns from not sent to false), key order and whitespace inside a schema do not.
/// </summary>
[TestFixture]
public class McpClientToolFingerprintTests
{
    private static readonly string Base = McpClientToolFingerprint.Of(McpPeerHost.ReadTool());

    [Test]
    public void The_same_tool_gives_the_same_lower_hex_fingerprint()
    {
        McpClientToolFingerprint.Of(McpPeerHost.ReadTool()).ShouldBe(Base);
        Base.Length.ShouldBe(64);
        Base.ShouldBe(Base.ToLowerInvariant());
    }

    [Test]
    public void Every_covered_field_changes_it()
    {
        Changed(tool => tool.Name = "other");
        Changed(tool => tool.Title = "A title");
        Changed(tool => tool.Description = "Lists the items!");
        Changed(tool => tool.InputSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement);
        Changed(tool => tool.OutputSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement);
        Changed(tool => tool.Annotations!.ReadOnlyHint = false);
        Changed(tool => tool.Annotations!.DestructiveHint = true);
        Changed(tool => tool.Annotations!.IdempotentHint = false);
        Changed(tool => tool.Annotations!.OpenWorldHint = true);
        Changed(tool => tool.Annotations!.OpenWorldHint = null);
    }

    [Test]
    public void Key_order_and_whitespace_in_a_schema_do_not_change_it()
    {
        var reordered = McpPeerHost.ReadTool();
        reordered.InputSchema = JsonDocument.Parse("{ \"properties\" : { \"filter\" : { \"type\" : \"string\" } }, \"type\" : \"object\" }").RootElement;

        McpClientToolFingerprint.Of(reordered).ShouldBe(Base);
    }

    private static void Changed(Action<Tool> change)
    {
        var tool = McpPeerHost.ReadTool();
        change(tool);
        McpClientToolFingerprint.Of(tool).ShouldNotBe(Base);
    }
}
