// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// Holds the value in memory. Without an origin (no house to follow and no own table) it is the default. With one, nothing is known
/// until a stored value or a fresh answer was read; one gate keeps reads and answers in their order. While the question of a deletion
/// run fails, the run is told that nothing has expired, for <see cref="UnansweredHold"/> since the last answer or the start.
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

    internal static readonly TimeSpan UnansweredHold = TimeSpan.FromHours(24);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _answeredTicks = time.GetUtcNow().UtcTicks;
    private volatile ConversationRetentionState? _state =
        services.IsService(typeof(IConversationRetentionOrigin)) ? null : ConversationRetentionState.Default;

    internal bool HasOrigin { get; } = services.IsService(typeof(IConversationRetentionOrigin));

    internal bool IsLoaded => _state is not null;

    public int? Days => _state?.InForce(time.GetUtcNow().UtcDateTime);

    public DateTime? ExpiredAtOrBefore(DateTime nowUtc) => Days is { } days ? nowUtc.AddDays(-days) : null;

    public async Task<DateTime?> ExpiredAtOrBeforeFreshAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        // Failed: the house may keep longer by now than what is held.
        return !await RefreshAsync(cancellationToken)
            && time.GetUtcNow().UtcTicks - Interlocked.Read(ref _answeredTicks) < UnansweredHold.Ticks
                ? null
                : ExpiredAtOrBefore(nowUtc);
    }

    /// <summary>Reads the stored value when none is held yet; a failure leaves it at that.</summary>
    internal Task LoadAsync(CancellationToken cancellationToken) =>
        InOrderAsync((origin, token) => LoadStoredAsync(origin, token), cancellationToken);

    /// <summary>Asks anew within <see cref="AskTimeout"/>; every failure keeps what is held.</summary>
    /// <returns>False when the question failed</returns>
    internal async Task<bool> RefreshAsync(CancellationToken cancellationToken)
    {
        var answered = !HasOrigin;
        await InOrderAsync(
            async (origin, token) =>
            {
                await LoadStoredAsync(origin, token);
                await SettleAsync(origin, token);
                var asked = await origin.AskAsync(token);
                answered = true;
                Interlocked.Exchange(ref _answeredTicks, time.GetUtcNow().UtcTicks);
                if (asked is null)
                {
                    return;
                }

                var now = time.GetUtcNow().UtcDateTime;
                var held = origin.Held(asked);
                if (held.InForce(now) is not { } days)
                {
                    return;
                }

                // A longer value counts even if it cannot be stored; a shorter one only once it is stored.
                if (_state is null || days >= _state.InForce(now))
                {
                    _state = held;
                    await origin.KeepAsync(asked, token);
                }
                else
                {
                    await origin.KeepAsync(asked, token);
                    _state = held;
                }
            },
            cancellationToken);
        return answered;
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

    private async Task SettleAsync(IConversationRetentionOrigin origin, CancellationToken cancellationToken)
    {
        try
        {
            if (await origin.SettleAsync(cancellationToken) is { } due)
            {
                _state = due;
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The waiting conversation retention could not be settled ({ExceptionType})", exception.GetType().Name);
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
