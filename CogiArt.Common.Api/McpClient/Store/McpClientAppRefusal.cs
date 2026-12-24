// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// The owner's no to a connection with another app, in <c>mcp_client_app_refusal</c>: written when the owner deletes such a connection,
/// by the owner reset and after a restore. While it stands a setup connects to that app only after a new yes; connecting again removes it.
/// </summary>
public class McpClientAppRefusal
{
    public int OwnerId { get; set; }

    [MaxLength(McpClientFieldLimits.KeyLength)]
    public string App { get; set; } = string.Empty;

    public DateTime OccurredUtc { get; set; }

    public override string ToString() => nameof(McpClientAppRefusal);
}
