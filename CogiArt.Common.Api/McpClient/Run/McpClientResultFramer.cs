// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>The framer over <see cref="McpClientResultFrame"/>.</summary>
internal sealed class McpClientResultFramer : IMcpClientResultFramer
{
    public JsonObject Build(CallToolResult result, string connectionName, string toolName, string notice, int maxChars) =>
        McpClientResultFrame.Build(result, connectionName, toolName, notice, maxChars);
}
