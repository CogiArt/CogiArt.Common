// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Mcp.Auth;

/// <summary>
/// Counts failed MCP sign-ins in memory, per client key (<see cref="McpClientAddress"/>) and over all clients, each in a fixed window
/// of <see cref="KcMcpLimits.FailureWindowSeconds"/> that opens at its first failure. A client whose own window is full is blocked: the
/// token handler asks <see cref="IsBlocked"/> before it reads, hashes or looks up the token, so a blocked client costs no hash and no
/// database query (and a valid token from that address is refused too until the window ends). A full global window
/// (<see cref="IsUnderAttack"/>) blocks nobody by itself: the handler then refuses only malformed tokens and still looks up well-formed
/// ones (one indexed query), so bad tokens sprayed from many addresses cannot lock out every legitimate client; the start of such a
/// window is logged once as a warning. At most <see cref="KcMcpLimits.MaxTrackedAddresses"/> keys are counted; a new key while full first
/// drops ended windows, then the oldest window (an attacker with that many addresses can clear its own window; the global state then
/// still refuses its malformed tokens). A singleton; a restart clears it.
/// </summary>
/// <param name="options">The limits</param>
/// <param name="time">The clock</param>
/// <param name="logger">Receives the one warning per full global window (counts only, never an address or a token)</param>
public sealed class McpFailureBrake(IOptions<KlacksCommonOptions> options, TimeProvider time, ILogger<McpFailureBrake> logger)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, FailureWindow> _windows = new(StringComparer.Ordinal);
    private FailureWindow _global = new(DateTimeOffset.MinValue, 0);
    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    /// <summary>True when this client's own failure window is full.</summary>
    /// <param name="clientKey">The client's key</param>
    public bool IsBlocked(string clientKey)
    {
        var limits = options.Value.Mcp.Limits;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            return _windows.TryGetValue(clientKey, out var client) && IsFull(client, now, Window(limits), limits.FailedSignInsPerAddress);
        }
    }

    /// <summary>True while the global failure window is full: malformed tokens are then refused without counting.</summary>
    public bool IsUnderAttack()
    {
        var limits = options.Value.Mcp.Limits;
        lock (_gate)
        {
            return IsFull(_global, time.GetUtcNow(), Window(limits), limits.FailedSignInsGlobal);
        }
    }

    /// <param name="clientKey">The client's key</param>
    public void RegisterFailure(string clientKey)
    {
        var limits = options.Value.Mcp.Limits;
        bool globalJustFull;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var window = Window(limits);
            Prune(now, window);
            _global = Count(_global, now, window);
            globalJustFull = _global.Failures == limits.FailedSignInsGlobal;
            if (_windows.TryGetValue(clientKey, out var client))
            {
                _windows[clientKey] = Count(client, now, window);
            }
            else
            {
                MakeRoom(now, window, limits.MaxTrackedAddresses);
                _windows[clientKey] = new FailureWindow(now, 1);
            }
        }

        if (globalJustFull)
        {
            logger.LogWarning(GlobalWindowFullMessage, limits.FailedSignInsGlobal, limits.FailureWindowSeconds);
        }
    }

    public override string ToString() => nameof(McpFailureBrake);

    private const string GlobalWindowFullMessage =
        "MCP sign-in failures reached {Failures} within {Seconds} s over all clients; malformed tokens are refused until the window ends.";

    private static TimeSpan Window(KcMcpLimits limits) => TimeSpan.FromSeconds(limits.FailureWindowSeconds);

    private static bool IsFull(FailureWindow counted, DateTimeOffset now, TimeSpan window, int limit) =>
        now - counted.Start < window && counted.Failures >= limit;

    private static FailureWindow Count(FailureWindow counted, DateTimeOffset now, TimeSpan window) =>
        now - counted.Start >= window ? new FailureWindow(now, 1) : counted with { Failures = counted.Failures + 1 };

    private void MakeRoom(DateTimeOffset now, TimeSpan window, int maxTracked)
    {
        if (_windows.Count < maxTracked)
        {
            return;
        }

        _lastPrune = DateTimeOffset.MinValue;
        Prune(now, window);
        while (_windows.Count >= maxTracked)
        {
            _windows.Remove(_windows.MinBy(entry => entry.Value.Start).Key);
        }
    }

    private void Prune(DateTimeOffset now, TimeSpan window)
    {
        if (now - _lastPrune < window)
        {
            return;
        }

        _lastPrune = now;
        foreach (var key in _windows.Where(entry => now - entry.Value.Start >= window).Select(entry => entry.Key).ToList())
        {
            _windows.Remove(key);
        }
    }

    private readonly record struct FailureWindow(DateTimeOffset Start, int Failures);
}
