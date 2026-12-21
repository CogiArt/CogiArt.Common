// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Mcp.Tokens;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// An owner gate whose disabled owners a test sets; it counts its calls.
/// </summary>
internal sealed class SwitchableOwnerGate : IMcpOwnerGate
{
    private readonly ConcurrentDictionary<int, bool> _disabled = new();
    private int _calls;

    internal int Calls => Volatile.Read(ref _calls);

    internal void Disable(int ownerId) => _disabled[ownerId] = true;

    public Task<bool> IsOwnerActiveAsync(int ownerId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        return Task.FromResult(!_disabled.ContainsKey(ownerId));
    }
}
