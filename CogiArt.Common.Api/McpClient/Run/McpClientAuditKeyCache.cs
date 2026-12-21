// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Audit;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The McpClient area's own audit key cache (a singleton), so it never shares the opened key of another area.
/// </summary>
public sealed class McpClientAuditKeyCache
{
    public KcAuditKeyCache Value { get; } = new();

    public override string ToString() => nameof(McpClientAuditKeyCache);
}
