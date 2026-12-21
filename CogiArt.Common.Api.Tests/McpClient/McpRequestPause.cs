// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// Holds the first outgoing request of the area's named client whose JSON-RPC method is <see cref="Method"/> before it leaves the
/// client, so a test can change the server (stop it, start another on the same port) in the window between two steps of one operation.
/// </summary>
/// <param name="method">The JSON-RPC method to hold, e.g. tools/call</param>
internal sealed class McpRequestPause(string method)
{
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _taken;

    internal string Method { get; } = method;

    /// <summary>Only an armed pause holds a request.</summary>
    internal bool Armed { get; set; }

    /// <summary>Completes when the held request has arrived at the pause.</summary>
    internal Task Reached => _reached.Task;

    /// <summary>Lets the held request go on.</summary>
    internal void Release() => _released.TrySetResult();

    internal async Task HoldAsync(CancellationToken cancellationToken)
    {
        if (!Armed || Interlocked.Exchange(ref _taken, 1) != 0)
        {
            return;
        }

        _reached.TrySetResult();
        await _released.Task.WaitAsync(cancellationToken);
    }
}