// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Text;
using Klacks.Common.Api.Mcp.Jobs;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Mcp.Tokens;

/// <summary>
/// Creates, lists and revokes MCP tokens for the current owner; a revocation is written first and then cancels the token's running
/// jobs. Works without HTTP, so a headless host can manage tokens too.
/// </summary>
/// <param name="tokens">The token store</param>
/// <param name="visibility">The app's rule which tokens the caller sees and may revoke</param>
/// <param name="owner">The current owner; a new token belongs to it</param>
/// <param name="options">Prefix, lifetime, limit and scopes</param>
/// <param name="time">The clock</param>
/// <param name="jobs">The job registry; a revocation cancels the token's running jobs after it is written (always registered by the
/// library; null only when a test builds the service by hand)</param>
public sealed class McpTokenService(
    IMcpTokenRepository tokens,
    IMcpTokenVisibility visibility,
    ICurrentOwnerId owner,
    IOptions<KlacksCommonOptions> options,
    TimeProvider time,
    McpJobRegistry? jobs = null)
{
    public const int ListLimit = 200;

    public async Task<McpTokenCreateResult> CreateAsync(string? label, string? scope, CancellationToken cancellationToken)
    {
        var mcp = options.Value.Mcp;
        var trimmed = label?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > McpFieldLimits.LabelLength
            || TextSanitizer.Clean(trimmed, McpFieldLimits.LabelLength, allowLineBreaks: false) != trimmed)
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.InvalidLabel, null);
        }

        var effectiveScope = scope ?? mcp.DefaultScope;
        if (effectiveScope is not null && !mcp.Scopes.Contains(effectiveScope, StringComparer.Ordinal))
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.InvalidScope, null);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var generated = McpTokenGenerator.Generate(mcp.TokenPrefix);
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = owner.Value,
            Label = trimmed,
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Scope = effectiveScope,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(mcp.TokenLifetimeDays),
        };
        if (!await tokens.AddWithinLimitAsync(token, mcp.MaxActiveTokensPerOwner, now, cancellationToken))
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.TooManyTokens, null);
        }

        return new McpTokenCreateResult(
            McpTokenCreateOutcome.Created,
            new McpTokenCreated(
                token.Id, token.Label, mcp.TokenPrefix, token.DisplaySuffix, token.Scope, token.CreatedUtc, token.ExpiresUtc, generated.PlainKey));
    }

    public async Task<IReadOnlyList<McpTokenSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var prefix = options.Value.Mcp.TokenPrefix;
        var stored = await tokens.ListAsync(visibility.Visible(), ListLimit, cancellationToken);
        return stored.Select(token => new McpTokenSummary(
                token.Id, token.Label, prefix, token.DisplaySuffix, token.Scope, token.StateAt(now), token.CreatedUtc, token.ExpiresUtc,
                token.LastUsedUtc, token.RevokedUtc))
            .ToList();
    }

    public async Task<bool> RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await tokens.RevokeAsync(id, visibility.Visible(), time.GetUtcNow().UtcDateTime, cancellationToken))
        {
            return false;
        }

        jobs?.CancelFor(id);
        return true;
    }
}
