// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>Stands for an answer whose processing fails in a way nobody foresaw.</summary>
internal sealed class ThrowingResultFramer(Func<Exception> failure) : IMcpClientResultFramer
{
    public JsonObject Build(CallToolResult result, string connectionName, string toolName, string notice, int maxChars) => throw failure();
}
