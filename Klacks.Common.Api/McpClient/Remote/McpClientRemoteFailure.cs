// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Remote;

/// <summary>
/// Why a remote operation failed, derived from status codes and exception types only (never from a server's text): refused token
/// (401/403), no connection, an address outside the rule, a redirect, the deadline, an answer over the cap, an answer that is no MCP,
/// a server error (5xx), or no free slot within the deadline.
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
}
