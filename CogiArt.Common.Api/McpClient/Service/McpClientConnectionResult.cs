// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// The result of an owner action on a connection and, when it was saved, the connection as the list shows it.
/// </summary>
public sealed record McpClientConnectionResult(McpClientConnectionOutcome Outcome, McpClientConnectionSummary? Connection = null);
