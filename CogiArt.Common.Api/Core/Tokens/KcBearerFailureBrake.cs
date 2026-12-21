// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Core.Tokens;

/// <summary>
/// Counts failed bearer sign-ins of one area in memory, in fixed windows of <see cref="KcBearerBrakeLimits.WindowSeconds"/> that open at
/// their first failure: per client key, malformed tokens over all clients, and failed lookups of well-formed tokens over all clients. A
/// client whose own window is full is blocked (<see cref="IsBlocked"/>): the token handler asks before it reads, hashes or looks up the
/// token, so a blocked client costs no hash and no query. A full malformed window blocks nobody by itself: <see cref="RefusesMalformed"/>
/// then refuses only malformed tokens, a well-formed one still goes to the lookup, so bad tokens sprayed from many addresses cannot lock
/// out legitimate clients. Failed lookups have their own, higher ceiling (<see cref="LookupCeilingReached"/>). At most
/// <see cref="KcBearerBrakeLimits.MaxTrackedClients"/> keys are counted. A full window that has not ended is never evicted, so rotating
/// addresses cannot reset it; room comes from ended full windows and from below-limit windows, oldest first, each in O(1). With nothing
/// to evict a new key is not tracked and its malformed tokens are refused. The first failure that fills a global window is logged once
/// as a warning (area and counts only). Each area keeps its own instance (a singleton); a restart clears it.
/// </summary>
/// <param name="readLimits">Reads the area's current limits</param>
/// <param name="area">The area's name in the warning line</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives one warning per filled global window, never an address or a token</param>
public class KcBearerFailureBrake(Func<KcBearerBrakeLimits> readLimits, string area, TimeProvider time, ILogger logger)
{
    private const string MalformedWindowFullMessage =
        "{Area} sign-ins with malformed tokens reached {Failures} within {Seconds} s over all clients; such tokens are refused until the window ends.";
    private const string LookupWindowFullMessage =
        "{Area} sign-ins with unknown well-formed tokens reached {Failures} within {Seconds} s over all clients; failing lookups are answered 429.";
    private readonly Lock _gate = new();
    private readonly Dictionary<string, LinkedListNode<ClientWindow>> _clients = new(StringComparer.Ordinal);
    private readonly LinkedList<ClientWindow> _open = new();
    private readonly LinkedList<ClientWindow> _full = new();
    private GlobalWindow _malformed;
    private GlobalWindow _lookups;

    /// <summary>True when this client's own failure window is full and has not ended.</summary>
    /// <param name="clientKey">The client's key</param>
    public bool IsBlocked(string clientKey)
    {
        lock (_gate)
        {
            return _clients.TryGetValue(clientKey, out var node) && node.List == _full && !HasEnded(node.Value.Start, time.GetUtcNow());
        }
    }

    /// <summary>True while malformed tokens of this client are refused: the malformed window is full, or the client cannot be tracked.</summary>
    /// <param name="clientKey">The client's key</param>
    public bool RefusesMalformed(string clientKey)
    {
        var limits = readLimits();
        lock (_gate)
        {
            var now = time.GetUtcNow();
            return IsFull(_malformed, now, limits.FailedMalformedGlobal)
                || (!_clients.ContainsKey(clientKey) && _clients.Count >= limits.MaxTrackedClients && !CanEvict(now));
        }
    }

    /// <summary>True while the failed lookups over all clients exceed their ceiling.</summary>
    public bool LookupCeilingReached()
    {
        var limits = readLimits();
        lock (_gate)
        {
            return IsFull(_lookups, time.GetUtcNow(), limits.FailedLookupsGlobal);
        }
    }

    /// <param name="clientKey">The client's key</param>
    /// <param name="wellFormed">True when the token had the right shape and its lookup failed</param>
    public void RegisterFailure(string clientKey, bool wellFormed)
    {
        var limits = readLimits();
        string? filled = null;
        int filledLimit;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            if (wellFormed)
            {
                _lookups = Count(_lookups, now);
                filled = _lookups.Failures == limits.FailedLookupsGlobal ? LookupWindowFullMessage : null;
                filledLimit = limits.FailedLookupsGlobal;
            }
            else
            {
                _malformed = Count(_malformed, now);
                filled = _malformed.Failures == limits.FailedMalformedGlobal ? MalformedWindowFullMessage : null;
                filledLimit = limits.FailedMalformedGlobal;
            }

            CountClient(clientKey, now, limits);
        }

        if (filled is not null)
        {
            logger.LogWarning(filled, area, filledLimit, limits.WindowSeconds);
        }
    }

    public override string ToString() => GetType().Name;

    private TimeSpan Window => TimeSpan.FromSeconds(readLimits().WindowSeconds);

    private bool HasEnded(DateTimeOffset start, DateTimeOffset now) => now - start >= Window;

    private bool IsFull(GlobalWindow window, DateTimeOffset now, int limit) => !HasEnded(window.Start, now) && window.Failures >= limit;

    private GlobalWindow Count(GlobalWindow window, DateTimeOffset now) =>
        HasEnded(window.Start, now) ? new GlobalWindow(now, 1) : window with { Failures = window.Failures + 1 };

    private void CountClient(string clientKey, DateTimeOffset now, KcBearerBrakeLimits limits)
    {
        if (_clients.TryGetValue(clientKey, out var node))
        {
            node.List!.Remove(node);
            node.Value = HasEnded(node.Value.Start, now)
                ? new ClientWindow(clientKey, now, 1)
                : node.Value with { Failures = node.Value.Failures + 1 };
        }
        else
        {
            if (!MakeRoom(now, limits.MaxTrackedClients))
            {
                return;
            }

            node = new LinkedListNode<ClientWindow>(new ClientWindow(clientKey, now, 1));
            _clients[clientKey] = node;
        }

        (node.Value.Failures >= limits.FailedPerClient ? _full : _open).AddLast(node);
    }

    private bool MakeRoom(DateTimeOffset now, int maxTracked)
    {
        while (_clients.Count >= maxTracked)
        {
            var victim = _full.First is { } oldestFull && HasEnded(oldestFull.Value.Start, now) ? oldestFull : _open.First;
            if (victim is null)
            {
                return false;
            }

            victim.List!.Remove(victim);
            _clients.Remove(victim.Value.Key);
        }

        return true;
    }

    private bool CanEvict(DateTimeOffset now) => _open.First is not null || (_full.First is { } oldestFull && HasEnded(oldestFull.Value.Start, now));

    private readonly record struct ClientWindow(string Key, DateTimeOffset Start, int Failures);

    private readonly record struct GlobalWindow(DateTimeOffset Start, int Failures);
}
