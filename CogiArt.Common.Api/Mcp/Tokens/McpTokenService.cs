// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Mcp.Jobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Creates, lists and revokes MCP tokens for the current owner. A scope of <see cref="KcMcpOptions.ConfirmScopes"/> needs the owner's
/// explicit confirmation; the list carries the app's call count per token when it registered an <see cref="IMcpTokenCallCounter"/>. A label is refused when it holds a control character (Unicode Cc) or a
/// format character (Unicode Cf: bidirectional overrides, zero-width characters, the byte order mark, tag characters, also the
/// zero-width joiner), so the list cannot show a name that reads differently from what it is. A revocation is written first and then cancels the token's running
/// jobs. <see cref="RevokeAllForOwnerAsync"/> is for the app when it disables a user. Works without HTTP, so a headless host can manage
/// tokens too.
/// </summary>
/// <param name="tokens">The token store</param>
/// <param name="visibility">The app's rule which tokens the caller sees and may revoke</param>
/// <param name="owner">The current owner; a new token belongs to it</param>
/// <param name="options">Prefix, lifetime, limit and scopes</param>
/// <param name="time">The clock</param>
/// <param name="jobs">The job registry; a revocation cancels the token's running jobs after it is written (always registered by the
/// library; null only when a test builds the service by hand)</param>
/// <param name="callCounter">The app's call count per token (<see cref="IMcpTokenCallCounter"/>); null when the app registered none, then
/// the list carries no count</param>
/// <param name="logger">Receives the type of an exception of the call counter (the list is then answered without counts)</param>
public sealed class McpTokenService(
    IMcpTokenRepository tokens,
    IMcpTokenVisibility visibility,
    ICurrentOwnerId owner,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    McpJobRegistry? jobs = null,
    IMcpTokenCallCounter? callCounter = null,
    ILogger<McpTokenService>? logger = null)
{
    public const int ListLimit = 200;

    private const string CountFailedMessage = "The MCP call counter failed ({ExceptionType}); the token list carries no counts";

    /// <summary>The days the call count covers, or null without a call counter (or with one whose window is not positive).</summary>
    public int? CallCountWindowDays => callCounter is { WindowDays: > 0 } counter ? counter.WindowDays : null;

    /// <param name="label">The owner's name for the token</param>
    /// <param name="scope">One of the declared scopes; null takes the default</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <remarks>Without a confirmation: a scope of <see cref="KcMcpOptions.ConfirmScopes"/> is refused with
    /// <see cref="McpTokenCreateOutcome.ConfirmationMissing"/>.</remarks>
    public Task<McpTokenCreateResult> CreateAsync(string? label, string? scope, CancellationToken cancellationToken) =>
        CreateAsync(label, scope, confirmed: false, cancellationToken);

    /// <param name="label">The owner's name for the token</param>
    /// <param name="scope">One of the declared scopes; null takes the default</param>
    /// <param name="confirmed">The owner confirmed a scope of <see cref="KcMcpOptions.ConfirmScopes"/> explicitly</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <remarks>It does not look at any session. The library's route does so for sessions of the library's Auth area, in the transaction
    /// that stores the token. An app with sessions of its own has to check its session again in that transaction itself, or a request
    /// already under way leaves a token behind that was created after the session ended.</remarks>
    public async Task<McpTokenCreateResult> CreateAsync(string? label, string? scope, bool confirmed, CancellationToken cancellationToken)
    {
        var mcp = options.Value.Mcp;
        var trimmed = label?.Trim() ?? string.Empty;
        if (!IsLabelValid(trimmed))
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.InvalidLabel, null);
        }

        var effectiveScope = scope ?? mcp.DefaultScope;
        if (effectiveScope is not null && !mcp.Scopes.Contains(effectiveScope, StringComparer.Ordinal))
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.InvalidScope, null);
        }

        if (mcp.NeedsConfirmation(effectiveScope) && !confirmed)
        {
            return new McpTokenCreateResult(McpTokenCreateOutcome.ConfirmationMissing, null);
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
        var counts = await CountsAsync(stored.Select(token => token.Id).ToList(), cancellationToken);
        return stored.Select(token => new McpTokenSummary(
                token.Id, token.Label, prefix, token.DisplaySuffix, token.Scope, token.StateAt(now), token.CreatedUtc, token.ExpiresUtc,
                token.LastUsedUtc, token.RevokedUtc, CountOf(counts, token.Id), token.IssuedFor, token.RenewedUtc))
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

    /// <summary>
    /// Revokes every token of the owner, whatever the visibility hook and the current owner say, and then cancels the owner's running
    /// jobs. For the app when it disables or deletes a user; it has no route, the app decides who may call it.
    /// </summary>
    /// <param name="ownerId">The owner whose tokens stop working</param>
    /// <param name="cancellationToken">Ends the write early</param>
    /// <returns>How many tokens were revoked now</returns>
    public async Task<int> RevokeAllForOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var revoked = await tokens.RevokeAllForOwnerAsync(ownerId, time.GetUtcNow().UtcDateTime, cancellationToken);
        jobs?.CancelForOwner(ownerId);
        return revoked;
    }

    private async Task<IReadOnlyDictionary<Guid, int>?> CountsAsync(IReadOnlyList<Guid> tokenIds, CancellationToken cancellationToken)
    {
        try
        {
            if (CallCountWindowDays is null)
            {
                return null;
            }

            return tokenIds.Count == 0 ? new Dictionary<Guid, int>() : await callCounter!.CountAsync(tokenIds, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogWarning(CountFailedMessage, exception.GetType().Name);
            return null;
        }
    }

    private static int? CountOf(IReadOnlyDictionary<Guid, int>? counts, Guid tokenId) =>
        counts is null ? null : Math.Max(counts.GetValueOrDefault(tokenId), 0);

    /// <param name="label">A label without outer spaces</param>
    internal static bool IsLabelValid(string? label) =>
        label is { Length: > 0 and <= McpFieldLimits.LabelLength }
        && label.Trim() == label
        && TextSanitizer.Clean(label, McpFieldLimits.LabelLength, allowLineBreaks: false) == label
        && !HasFormatCharacter(label);

    private static bool HasFormatCharacter(string label) =>
        label.EnumerateRunes().Any(rune => Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format);
}
