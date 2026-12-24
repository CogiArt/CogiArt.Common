// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// One MCP access token, in <c>mcp_access_token</c>. Only the lower-case hex SHA-256 of the token string is stored
/// (<see cref="TokenHash"/>), never the token; <see cref="DisplaySuffix"/> is its last four characters for the list. <see cref="OwnerId"/>
/// is the owner who created it (the app's <c>ICurrentOwnerId</c>), <see cref="Scope"/> an app-defined word or null. A token is refused
/// once it is revoked or expired: <see cref="StateAt"/> and <see cref="ActiveAt"/> are the one rule for that (a revocation wins, a token
/// whose expiry equals the moment is expired). A renewal puts a second secret beside the first in the same row (<c>Renewal*</c>): the
/// first one stays valid until the second is used once, an unused second one lapses. The string form names the type only, so a log line never shows hash, suffix or label.
/// </summary>
public class McpAccessToken
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(McpFieldLimits.LabelLength)]
    public string Label { get; set; } = string.Empty;

    [MaxLength(McpFieldLimits.TokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(McpFieldLimits.DisplaySuffixLength)]
    public string DisplaySuffix { get; set; } = string.Empty;

    [MaxLength(McpFieldLimits.ScopeLength)]
    public string? Scope { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }

    /// <summary>The app the setup issued the token for (one row per app, never cleaned up); null for a token the owner created.</summary>
    [MaxLength(McpFieldLimits.IssuedForLength)]
    public string? IssuedFor { get; set; }

    /// <summary>When a renewed secret last became the token's secret; null when never.</summary>
    public DateTime? RenewedUtc { get; set; }

    /// <summary>The hash of the renewed secret while it waits for its first use; null when none waits.</summary>
    [MaxLength(McpFieldLimits.TokenHashLength)]
    public string? RenewalHash { get; set; }

    [MaxLength(McpFieldLimits.DisplaySuffixLength)]
    public string? RenewalSuffix { get; set; }

    /// <summary>The expiry the token gets when the renewed secret is used.</summary>
    public DateTime? RenewalExpiresUtc { get; set; }

    /// <summary>When the renewed secret was made; it lapses <see cref="RenewalWindow"/> later.</summary>
    public DateTime? RenewalSetUtc { get; set; }

    /// <summary>How long a renewed secret waits for its first use.</summary>
    public static readonly TimeSpan RenewalWindow = TimeSpan.FromMinutes(10);

    /// <param name="nowUtc">The moment the state is taken at</param>
    public McpTokenState StateAt(DateTime nowUtc) =>
        RevokedUtc is not null ? McpTokenState.Revoked : ExpiresUtc <= nowUtc ? McpTokenState.Expired : McpTokenState.Active;

    /// <summary>The query form of <see cref="StateAt"/> equal to <see cref="McpTokenState.Active"/>.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<McpAccessToken, bool>> ActiveAt(DateTime nowUtc) =>
        token => token.RevokedUtc == null && token.ExpiresUtc > nowUtc;

    public override string ToString() => nameof(McpAccessToken);
}
