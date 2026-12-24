// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// A call that waits for the owner: what the app's confirmation card shows in full (app, tool, the exact arguments that will be sent)
/// and until when it can be confirmed. <see cref="Reason"/> is what the card says about why it asks.
/// </summary>
public sealed record McpClientPendingCall(
    Guid Id, string ConnectionName, string ToolName, string? Title, JsonObject Arguments, DateTime ExpiresUtc,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientConfirmReason>))] McpClientConfirmReason Reason);
