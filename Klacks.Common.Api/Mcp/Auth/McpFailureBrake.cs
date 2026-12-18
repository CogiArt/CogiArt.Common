// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Mcp.Auth;

/// <summary>
/// Counts failed MCP sign-ins in memory, per client key (<see cref="McpClientAddress"/>) and over all clients, each in a fixed window
/// of <see cref="KcMcpLimits.FailureWindowSeconds"/> that opens at its first failure. A full window blocks: the token handler asks
/// <see cref="IsBlocked"/> before it reads, hashes or looks up the token, so a blocked client costs no hash and no database query (and a
/// valid token from a blocked address is refused too until the window ends). At most <see cref="KcMcpLimits.MaxTrackedAddresses"/> keys
/// are counted; a new key while full is blocked (never an eviction, which would let a client clear its own window). A singleton; a
/// restart clears it.
/// </summary>
/// <param name="options">The limits</param>
/// <param name="time">The clock</param>
public sealed class McpFailureBrake(IOptions<KlacksCommonOptions> options, TimeProvider time)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, FailureWindow> _windows = new(StringComparer.Ordinal);
    private FailureWindow _global = new(DateTimeOffset.MinValue, 0);
    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    /// <param name="clientKey">The client's key</param>
    public bool IsBlocked(string clientKey)
    {
        var limits = options.Value.Mcp.Limits;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var window = Window(limits);
            Prune(now, window);
            if (IsFull(_global, now, window, limits.FailedSignInsGlobal))
            {
                return true;
            }

            return _windows.TryGetValue(clientKey, out var client)
                ? IsFull(client, now, window, limits.FailedSignInsPerAddress)
                : _windows.Count >= limits.MaxTrackedAddresses;
        }
    }

    /// <param name="clientKey">The client's key</param>
    public void RegisterFailure(string clientKey)
    {
        var limits = options.Value.Mcp.Limits;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var window = Window(limits);
            _global = Count(_global, now, window);
            if (_windows.TryGetValue(clientKey, out var client))
            {
                _windows[clientKey] = Count(client, now, window);
            }
            else if (_windows.Count < limits.MaxTrackedAddresses)
            {
                _windows[clientKey] = new FailureWindow(now, 1);
            }
        }
    }

    public override string ToString() => nameof(McpFailureBrake);

    private static TimeSpan Window(KcMcpLimits limits) => TimeSpan.FromSeconds(limits.FailureWindowSeconds);

    private static bool IsFull(FailureWindow counted, DateTimeOffset now, TimeSpan window, int limit) =>
        now - counted.Start < window && counted.Failures >= limit;

    private static FailureWindow Count(FailureWindow counted, DateTimeOffset now, TimeSpan window) =>
        now - counted.Start >= window ? new FailureWindow(now, 1) : counted with { Failures = counted.Failures + 1 };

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
