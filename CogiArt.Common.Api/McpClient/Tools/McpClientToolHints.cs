// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The four hints a server gave for a tool; null where it sent none.
/// </summary>
public sealed record McpClientToolHints(bool? ReadOnly, bool? Destructive, bool? Idempotent, bool? OpenWorld);
