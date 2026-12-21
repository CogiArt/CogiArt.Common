// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The caller cancelled a tool call after its request had begun to go out and no refusal came back, so the tool may have run. It is an
/// <see cref="OperationCanceledException"/> with the caller's token (a caller that catches cancellations sees no difference); the run
/// turns it into OutcomeUnknown for a writing tool and passes it on for a reading one.
/// </summary>
public sealed class McpClientCallAbortedAfterSendException : OperationCanceledException
{
    private const string AbortedText = "The caller cancelled the tool call after it was sent.";

    /// <param name="durationMs">Milliseconds from the start of the call until the abort</param>
    /// <param name="inner">What the SDK threw</param>
    /// <param name="token">The caller's token</param>
    public McpClientCallAbortedAfterSendException(int durationMs, Exception inner, CancellationToken token)
        : base(AbortedText, inner, token)
    {
        DurationMs = durationMs;
    }

    public int DurationMs { get; }
}