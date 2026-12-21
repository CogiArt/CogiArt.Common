// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The time limit of one remote operation, the body included. The SDK sends with <see cref="HttpCompletionOption.ResponseHeadersRead"/>,
/// so a client <c>Timeout</c> would end only the wait for the headers and a server that sends its headers and then stalls would hold the
/// call; the area's client therefore has no timeout of its own and every operation runs under this linked token instead.
/// </summary>
internal static class McpClientCallDeadline
{
    /// <param name="seconds">The limit of the operation</param>
    /// <param name="cancellationToken">The caller's token</param>
    /// <returns>A source the caller disposes when the operation ends</returns>
    internal static CancellationTokenSource Start(int seconds, CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
        return deadline;
    }
}
