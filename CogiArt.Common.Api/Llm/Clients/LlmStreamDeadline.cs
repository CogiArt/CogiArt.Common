// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The idle limit of a streamed model call. A stream is read with <see cref="HttpCompletionOption.ResponseHeadersRead"/>, where the
/// client's <c>Timeout</c> ends with the headers, so a provider that sends its headers and then stalls would hold the call forever.
/// This limit is the caller's token, cancelled once the client's <c>Timeout</c> (5 minutes on the model client) passes without
/// progress: it runs from the start over the send and an error body, and <see cref="Restart"/> starts it again after every line read,
/// so a healthy stream may run as long as it keeps sending and only a stall ends it. There is no total cap beyond the caller's token;
/// an infinite <c>Timeout</c> leaves only the caller's token.
/// </summary>
/// <param name="limit">The longest wait without progress</param>
/// <param name="cancellationToken">The caller's token</param>
internal sealed class LlmStreamDeadline(TimeSpan limit, CancellationToken cancellationToken) : IDisposable
{
    private readonly CancellationTokenSource _source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

    internal CancellationToken Token => _source.Token;

    /// <param name="client">The client of the call; its <c>Timeout</c> is the idle limit</param>
    /// <param name="cancellationToken">The caller's token</param>
    internal static LlmStreamDeadline Start(HttpClient client, CancellationToken cancellationToken)
    {
        var deadline = new LlmStreamDeadline(client.Timeout, cancellationToken);
        deadline.Restart();
        return deadline;
    }

    /// <summary>Starts the idle limit again; called after every piece of progress.</summary>
    internal void Restart() => _source.CancelAfter(limit);

    public void Dispose() => _source.Dispose();
}
