// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using ModelContextProtocol;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The JSON-RPC error codes (SDK 2.4.0 <see cref="McpErrorCode"/>) with which a server refuses a tools/call before running it: an invalid
/// request, an unknown method, invalid parameters, a missing or mismatched <c>Mcp-*</c> header, an unsupported protocol version. Read
/// only from the SDK's <see cref="McpProtocolException"/> and its code, never from a message. Every other code stays open (the tool may
/// have run): an internal error can follow a partial write, a parse error could also come from the client side, a missing client
/// capability or a URL elicitation can be raised while the tool runs, and an unknown or app-defined code says nothing.
/// </summary>
internal static class McpClientRefusalCodes
{
    internal static readonly IReadOnlySet<McpErrorCode> RefusedBeforeRunning = new HashSet<McpErrorCode>
    {
        McpErrorCode.InvalidRequest,
        McpErrorCode.MethodNotFound,
        McpErrorCode.InvalidParams,
        McpErrorCode.HeaderMismatch,
        McpErrorCode.UnsupportedProtocolVersion,
    };

    /// <param name="exception">What the operation threw</param>
    /// <returns>True when the exception or one it wraps is the SDK's protocol exception with a refusal code</returns>
    internal static bool Refused(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is McpProtocolException protocol)
            {
                return RefusedBeforeRunning.Contains(protocol.ErrorCode);
            }
        }

        return false;
    }
}