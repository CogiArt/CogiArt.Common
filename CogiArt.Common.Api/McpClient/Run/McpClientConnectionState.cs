// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// A connection as the catalogue reports it, so the app can say plainly what is missing: its status at the last check, the tools that
/// run and the tools that wait for the owner's review (new, changed, or all of them after the server name changed).
/// </summary>
public sealed record McpClientConnectionState(
    Guid ConnectionId, string Key, string Name, bool Enabled, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientConnectionStatus>))] McpClientConnectionStatus Status, bool ServerChanged, int AcceptedTools,
    int PendingReviewTools);
