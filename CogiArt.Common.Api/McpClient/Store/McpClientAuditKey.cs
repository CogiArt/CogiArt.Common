// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The key of the audit's HMAC values, in <c>mcp_client_audit_key</c>: one row (<see cref="SingleId"/>), the 32 random bytes protected
/// by the app's Data Protection (<see cref="ProtectedKey"/>, never the plain key) and when it was made.
/// </summary>
public class McpClientAuditKey
{
    public const short SingleId = 1;

    public short Id { get; set; } = SingleId;

    public string ProtectedKey { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public override string ToString() => nameof(McpClientAuditKey);
}
