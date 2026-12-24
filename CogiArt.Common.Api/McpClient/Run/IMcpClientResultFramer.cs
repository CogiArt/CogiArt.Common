// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>Turns another app's result into the framed object the app gets; see <see cref="McpClientResultFrame"/>.</summary>
internal interface IMcpClientResultFramer
{
    JsonObject Build(CallToolResult result, string connectionName, string toolName, string notice, int maxChars);
}
