// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The result of a test or tool refresh: the status, what the server said about itself, how long it took and (for a refresh) the tools.
/// </summary>
public sealed record McpClientCheckResult(
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientConnectionStatus>))] McpClientConnectionStatus Status,
    string? ServerName, string? ServerVersion, string? ProtocolVersion, int DurationMs,
    IReadOnlyList<McpClientToolSummary>? Tools = null);
