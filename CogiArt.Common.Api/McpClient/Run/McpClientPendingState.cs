// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// A call waiting for the owner, held by its run: the tool row and the fingerprint it was accepted with (a change in between refuses
/// the call), the exact arguments, their HMAC, the end of the wait, and the address, token time and accepted server name of the
/// connection when it was stored (a change of any of them refuses the call too).
/// </summary>
internal sealed record McpClientPendingState(
    Guid Id, Guid ToolId, string Fingerprint, JsonObject Arguments, string ArgumentsHmac, int RequestBytes, DateTime ExpiresUtc,
    McpClientPendingCall Call, string BaseUrl, DateTime TokenSetUtc, string? AcceptedServerName);
