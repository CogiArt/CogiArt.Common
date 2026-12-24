// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// One connection to another app's MCP server, in <c>mcp_client_connection</c>: the owner's short key (prefix of the tool keys a model
/// sees) and label, the endpoint, the token protected by the app's Data Protection (never plain) with its last four characters for the
/// list, the server name and version seen at the last check and those the owner last accepted tools from, and the last check's status.
/// </summary>
public class McpClientConnection
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(McpClientFieldLimits.KeyLength)]
    public string Key { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.NameLength)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.BaseUrlLength)]
    public string BaseUrl { get; set; } = string.Empty;

    public string TokenProtected { get; set; } = string.Empty;

    [MaxLength(McpClientFieldLimits.DisplaySuffixLength)]
    public string DisplaySuffix { get; set; } = string.Empty;

    public DateTime TokenSetUtc { get; set; }

    /// <summary>When the other app stops taking the token, as whoever stored the token said; null when nobody said it.</summary>
    public DateTime? TokenExpiresUtc { get; set; }

    /// <summary>The id the other app gave the token when a setup made this connection; only then may a renewal change the secret. A token
    /// or an address the owner enters clears it.</summary>
    public Guid? RemoteTokenId { get; set; }

    /// <summary>A copy of <see cref="TokenSetUtc"/> from when the setup stored the token; see <see cref="SetupTokenId"/>.</summary>
    public DateTime? SetupTokenSetUtc { get; set; }

    /// <summary>A copy of <see cref="BaseUrl"/> from when the setup stored the token; see <see cref="SetupTokenId"/>.</summary>
    [MaxLength(McpClientFieldLimits.BaseUrlLength)]
    public string? SetupBaseUrl { get; set; }

    /// <summary>
    /// <see cref="RemoteTokenId"/> as long as token and address are still the ones the setup stored; else null, the connection is the owner's
    /// own then. An older version of the app that does not know these columns changes token or address without clearing the id.
    /// </summary>
    public Guid? SetupTokenId => SetupTokenSetUtc == TokenSetUtc && SetupBaseUrl == BaseUrl ? RemoteTokenId : null;

    /// <summary>When a renewal last changed the secret; <see cref="TokenSetUtc"/> stays, so waiting calls and running jobs go on.</summary>
    public DateTime? TokenRenewedUtc { get; set; }

    /// <summary>Since when renewing the secret fails; null after a success, a new secret or when none was tried.</summary>
    public DateTime? TokenRenewalFailedUtc { get; set; }

    /// <summary>The secret before a renewal the other app has not confirmed yet, protected like the current one; else null.</summary>
    public string? PreviousTokenProtected { get; set; }

    [MaxLength(McpClientFieldLimits.DisplaySuffixLength)]
    public string? PreviousDisplaySuffix { get; set; }

    public DateTime? PreviousTokenExpiresUtc { get; set; }

    /// <summary><see cref="PreviousTokenProtected"/> while the connection is still the setup's; else null.</summary>
    public string? KeptTokenProtected => SetupTokenId is null ? null : PreviousTokenProtected;

    /// <summary>The end to show: while a renewal is open nobody knows which secret holds, so the earlier end counts.</summary>
    public DateTime? EarliestTokenEndUtc =>
        KeptTokenProtected is not null && PreviousTokenExpiresUtc is { } previous && !(TokenExpiresUtc < previous) ? previous : TokenExpiresUtc;

    /// <summary>Counts address and token changes; a concurrency token, so a refresh begun before a change stores nothing.</summary>
    public int EndpointVersion { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Whether the other app can pass content on to the internet or to other people, as the owner says; never taken from the server.
    /// Null (a row written before this column, or by an older version of the app) counts as yes.
    /// </summary>
    public bool? ReachesOutside { get; set; }

    [MaxLength(McpClientFieldLimits.ServerNameLength)]
    public string? ServerName { get; set; }

    [MaxLength(McpClientFieldLimits.ServerVersionLength)]
    public string? ServerVersion { get; set; }

    [MaxLength(McpClientFieldLimits.ServerNameLength)]
    public string? AcceptedServerName { get; set; }

    [MaxLength(McpClientFieldLimits.ServerVersionLength)]
    public string? AcceptedServerVersion { get; set; }

    [MaxLength(McpClientFieldLimits.ProtocolVersionLength)]
    public string? ProtocolVersion { get; set; }

    [MaxLength(McpClientFieldLimits.ScopesLength)]
    public string? ScopesSeen { get; set; }

    public DateTime? LastCheckedUtc { get; set; }

    public McpClientConnectionStatus LastStatus { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime UpdatedUtc { get; set; }

    /// <summary>Ties the connection to the other app's token as it is now, or with null makes it the owner's own.</summary>
    internal void Tie(Guid? remoteTokenId)
    {
        RemoteTokenId = remoteTokenId;
        SetupTokenSetUtc = remoteTokenId is null ? null : TokenSetUtc;
        SetupBaseUrl = remoteTokenId is null ? null : BaseUrl;
    }

    public override string ToString() => nameof(McpClientConnection);
}
