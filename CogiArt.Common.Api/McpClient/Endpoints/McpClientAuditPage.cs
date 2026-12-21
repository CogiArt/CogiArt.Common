// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// One page of the owner's audit, newest first, and the number of rows in all.
/// </summary>
public sealed record McpClientAuditPage(IReadOnlyList<McpClientAuditEntry> Items, int Total);
