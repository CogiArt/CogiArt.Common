// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The limits of remote operations running at the same time: one per connection address (a second operation on the same address waits)
/// and <c>McpClient.MaxConcurrentCalls</c> in the process. A caller waits for both only as long as its own deadline allows; the address
/// slot is taken first, so a waiting caller holds no process slot.
/// </summary>
/// <param name="options">The library options</param>
public sealed class McpClientConcurrencyGate(IOptions<CogiArtCommonOptions> options)
{
    private readonly SemaphoreSlim _slots = new(options.Value.McpClient.MaxConcurrentCalls, options.Value.McpClient.MaxConcurrentCalls);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _addresses = new(StringComparer.Ordinal);

    /// <param name="address">The connection's address</param>
    /// <param name="cancellationToken">The operation's deadline token</param>
    /// <returns>True when both slots were taken (release them with <see cref="Release"/>)</returns>
    public async Task<bool> EnterAsync(string address, CancellationToken cancellationToken)
    {
        var own = _addresses.GetOrAdd(address, _ => new SemaphoreSlim(1, 1));
        try
        {
            await own.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        try
        {
            await _slots.WaitAsync(cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            own.Release();
            return false;
        }
    }

    /// <param name="address">The address given to <see cref="EnterAsync"/></param>
    public void Release(string address)
    {
        _slots.Release();
        _addresses[address].Release();
    }

    public override string ToString() => nameof(McpClientConcurrencyGate);
}
