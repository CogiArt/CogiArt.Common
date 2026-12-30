// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Why a remote operation failed, derived from status codes and exception types only (never from a server's text): refused token
/// (401/403), no connection, an address outside the rule, a redirect, the deadline, an answer over the cap, an answer that is no MCP,
/// a server error (5xx), no free slot within the deadline, a stored token that could not be opened
/// (nothing was sent), or a tool call the caller withheld right before tools/call.
/// </summary>
public enum McpClientRemoteFailure
{
    Unauthorized = 0,
    Unreachable = 1,
    AddressRefused = 2,
    Redirected = 3,
    Timeout = 4,
    TooLarge = 5,
    ProtocolError = 6,
    ServerError = 7,
    Busy = 8,
    TokenUnreadable = 9,
    ServerChanged = 10,
    VersionChanged = 11,
    Withheld = 12,
}
