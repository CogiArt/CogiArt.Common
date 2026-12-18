// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm.Clients;

/// <summary>
/// The time limit of a streamed model call, the body included. A stream is read with <see cref="HttpCompletionOption.ResponseHeadersRead"/>,
/// where the client's <c>Timeout</c> ends with the headers, so a provider that sends its headers and then stalls would hold the call
/// forever; this limit is the caller's token, cancelled after the same <c>Timeout</c> (5 minutes on the model client), and covers the
/// send, an error body and every line of the stream. An infinite <c>Timeout</c> leaves only the caller's token.
/// </summary>
internal static class LlmStreamDeadline
{
    /// <param name="client">The client of the call; its <c>Timeout</c> is the limit</param>
    /// <param name="cancellationToken">The caller's token</param>
    /// <returns>A source the caller disposes when the stream ends</returns>
    internal static CancellationTokenSource Start(HttpClient client, CancellationToken cancellationToken)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(client.Timeout);
        return deadline;
    }
}
