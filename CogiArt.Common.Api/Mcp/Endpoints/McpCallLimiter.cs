// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// The call limit of the MCP route for signed-in tokens: fixed windows of <see cref="KcMcpLimits.CallWindowSeconds"/>, at most
/// <see cref="KcMcpLimits.CallsPerToken"/> per token, <see cref="KcMcpLimits.CallsPerOwner"/> over all tokens of one owner and
/// <see cref="KcMcpLimits.CallsGlobal"/> over all tokens. A refused call counts for none. Ended windows are dropped once per window
/// length (the number of tokens and owners is bounded by the active tokens). A singleton per process; a restart clears it.
/// </summary>
/// <param name="options">The limits</param>
/// <param name="time">The clock</param>
public sealed class McpCallLimiter(IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, CallWindow> _tokens = [];
    private readonly Dictionary<int, CallWindow> _owners = [];
    private CallWindow _global;
    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    /// <param name="caller">The signed-in token and its owner</param>
    /// <returns>True when the call may run; false when a window is full</returns>
    public bool TryAcquire(McpCaller caller)
    {
        var limits = options.Value.Mcp.Limits;
        var window = TimeSpan.FromSeconds(limits.CallWindowSeconds);
        lock (_gate)
        {
            var now = time.GetUtcNow();
            Prune(now, window);
            var global = Current(_global, now, window);
            var token = Current(_tokens.GetValueOrDefault(caller.TokenId), now, window);
            var owner = Current(_owners.GetValueOrDefault(caller.OwnerId), now, window);
            if (global.Calls >= limits.CallsGlobal || owner.Calls >= limits.CallsPerOwner || token.Calls >= limits.CallsPerToken)
            {
                return false;
            }

            _global = global with { Calls = global.Calls + 1 };
            _owners[caller.OwnerId] = owner with { Calls = owner.Calls + 1 };
            _tokens[caller.TokenId] = token with { Calls = token.Calls + 1 };
            return true;
        }
    }

    public override string ToString() => nameof(McpCallLimiter);

    private static CallWindow Current(CallWindow counted, DateTimeOffset now, TimeSpan window) =>
        now - counted.Start >= window ? new CallWindow(now, 0) : counted;

    private void Prune(DateTimeOffset now, TimeSpan window)
    {
        if (now - _lastPrune < window)
        {
            return;
        }

        _lastPrune = now;
        foreach (var key in _tokens.Where(entry => now - entry.Value.Start >= window).Select(entry => entry.Key).ToList())
        {
            _tokens.Remove(key);
        }

        foreach (var key in _owners.Where(entry => now - entry.Value.Start >= window).Select(entry => entry.Key).ToList())
        {
            _owners.Remove(key);
        }
    }

    private readonly record struct CallWindow(DateTimeOffset Start, int Calls);
}
