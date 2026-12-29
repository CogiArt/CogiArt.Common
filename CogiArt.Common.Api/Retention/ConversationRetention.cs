// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// Holds the value in memory. Without an origin (no house to follow and no own table) it is the default. With one, nothing is known
/// until a stored value or a fresh answer was read; one gate keeps reads and answers in their order. A deletion run that cannot be
/// completed deletes by the longest choice.
/// </summary>
/// <param name="scopes">Creates the scope the origin is read in</param>
/// <param name="services">Tells whether there is an origin</param>
/// <param name="time">The clock of the waiting value and of the time limit</param>
/// <param name="logger">Receives failure types</param>
public sealed class ConversationRetention(
    IServiceScopeFactory scopes, IServiceProviderIsService services, TimeProvider time, ILogger<ConversationRetention> logger)
    : IConversationRetention, IDisposable
{
    internal static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _noHouse;
    private volatile ConversationRetentionState? _state =
        services.IsService(typeof(IConversationRetentionOrigin)) ? null : ConversationRetentionState.Default;

    internal bool HasOrigin { get; } = services.IsService(typeof(IConversationRetentionOrigin));

    internal bool IsLoaded => _state is not null;

    public int? Days =>
        HeldDays is { } days && _noHouse ? Math.Max(days, KcConversationRetention.DefaultDays) : HeldDays;

    private int? HeldDays => _state?.InForce(time.GetUtcNow().UtcDateTime);

    public DateTime? ExpiredAtOrBefore(DateTime nowUtc) => Days is { } days ? nowUtc.AddDays(-days) : null;

    public async Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await RefreshAsync(cancellationToken) is { } days ? nowUtc.AddDays(-days) : null;

    /// <summary>Reads the stored value when none is held yet; a failure leaves it at that.</summary>
    internal Task LoadAsync(CancellationToken cancellationToken) =>
        InOrderAsync((origin, token) => LoadStoredAsync(origin, token), cancellationToken);

    /// <summary>Asks anew within <see cref="AskTimeout"/>; every failure keeps what is held.</summary>
    /// <returns>By how many days a deletion run may delete now; null: nothing</returns>
    internal async Task<int?> RefreshAsync(CancellationToken cancellationToken)
    {
        if (!HasOrigin)
        {
            return Days;
        }

        int? forRun = KcConversationRetention.Choices.Max();
        await InOrderAsync(
            async (origin, token) =>
            {
                await LoadStoredAsync(origin, token);
                var run = await origin.AskAsync(HeldDays, token);
                _state = run.Held ?? _state;
                _noHouse = run.NoHouse;
                forRun = run.Days;
            },
            cancellationToken);
        return forRun;
    }

    /// <summary>Reads the stored value anew after it was written here; unknown when that fails.</summary>
    internal async Task ReloadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _state = null;
        }
        finally
        {
            _gate.Release();
        }

        await LoadAsync(cancellationToken);
    }

    public void Dispose() => _gate.Dispose();

    private async Task LoadStoredAsync(IConversationRetentionOrigin origin, CancellationToken cancellationToken)
    {
        if (_state is not null)
        {
            return;
        }

        try
        {
            _state = await origin.ReadStoredAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The stored conversation retention could not be read ({ExceptionType})", exception.GetType().Name);
        }
    }

    private async Task InOrderAsync(
        Func<IConversationRetentionOrigin, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        if (!HasOrigin)
        {
            return;
        }

        using var limit = new CancellationTokenSource(AskTimeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await _gate.WaitAsync(linked.Token);
            try
            {
                using var scope = scopes.CreateScope();
                await work(scope.ServiceProvider.GetRequiredService<IConversationRetentionOrigin>(), linked.Token);
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The conversation retention could not be brought up to date ({ExceptionType})", exception.GetType().Name);
        }
    }
}
