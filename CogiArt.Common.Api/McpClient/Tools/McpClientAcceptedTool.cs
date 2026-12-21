// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The snapshot of a tool the owner accepted: the title, description and input schema the owner saw.
/// </summary>
public sealed record McpClientAcceptedTool(string? Title, string Description, JsonElement InputSchema);
