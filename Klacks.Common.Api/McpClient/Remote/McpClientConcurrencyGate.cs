// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.McpClient.Remote;

/// <summary>
/// The process-wide limit of remote operations running at the same time (<c>McpClient.MaxConcurrentCalls</c>): a caller waits for a
/// slot only as long as its own deadline allows.
/// </summary>
/// <param name="options">The library options</param>
public sealed class McpClientConcurrencyGate(IOptions<KlacksCommonOptions> options)
{
    private readonly SemaphoreSlim _slots = new(options.Value.McpClient.MaxConcurrentCalls, options.Value.McpClient.MaxConcurrentCalls);

    /// <param name="cancellationToken">The operation's deadline token</param>
    /// <returns>True when a slot was taken (release it with <see cref="Release"/>)</returns>
    public async Task<bool> EnterAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _slots.WaitAsync(cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Release() => _slots.Release();

    public override string ToString() => nameof(McpClientConcurrencyGate);
}
