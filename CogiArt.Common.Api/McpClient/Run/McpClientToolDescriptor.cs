// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using System.Text.Json;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// A tool the app may offer its model: the accepted snapshot only (never the live text of the server). The description is untrusted text
/// from another app; the app's prompt must say so.
/// </summary>
/// <param name="ToolKey">"&lt;connection key&gt;__&lt;tool name&gt;", the name the model calls</param>
/// <param name="Policy">Confirm or Allowed (Off is never listed)</param>
/// <param name="ReadOnlyHint">True when the accepted tool says it only reads and destroys nothing</param>
public sealed record McpClientToolDescriptor(
    string ToolKey, Guid ConnectionId, string ConnectionName, string ToolName, string? Title, string Description, JsonElement InputSchema,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy Policy, bool ReadOnlyHint);
