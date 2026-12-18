// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace Klacks.Common.Api.McpClient.Run;

/// <summary>
/// A call waiting for the owner, held by its run: the tool row and the fingerprint it was accepted with (a change in between refuses
/// the call), the exact arguments, their HMAC and the end of the wait.
/// </summary>
internal sealed record McpClientPendingState(
    Guid Id, Guid ToolId, string Fingerprint, JsonObject Arguments, string ArgumentsHmac, int RequestBytes, DateTime ExpiresUtc,
    McpClientPendingCall Call);
