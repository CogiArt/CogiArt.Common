// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// What one tool call's request did on the wire, for <see cref="McpClientCallSendHandler"/>: armed just before tools/call, the first POST
/// after that is the call; it counts as sent once its body began to go out to the connection (so a connect that failed, a refused
/// address or a deadline before the connection stood never counts), and the status of its answer is kept when one came. A call that was
/// sent may have run unless its answer was a redirect or a client error (the server refused it, e.g. 404 for a session it no longer
/// knows); a server error, an answer that broke off, a body that stalled until the deadline or no answer at all leave it open.
/// </summary>
internal sealed class McpClientCallSendState
{
    private const int NoStatus = 0;
    private const int FirstRefusalStatus = 300;
    private const int FirstServerErrorStatus = 500;

    private int _armed;
    private int _claimed;
    private int _sent;
    private int _status;

    internal bool MayHaveRun
    {
        get
        {
            var status = Volatile.Read(ref _status);
            return Volatile.Read(ref _sent) == 1 && (status == NoStatus || status < FirstRefusalStatus || status >= FirstServerErrorStatus);
        }
    }

    /// <summary>The call's request began to go out, whatever was answered.</summary>
    internal bool WasSent => Volatile.Read(ref _sent) == 1;

    internal void Arm() => Volatile.Write(ref _armed, 1);

    internal bool Claim() => Volatile.Read(ref _armed) == 1 && Interlocked.Exchange(ref _claimed, 1) == 0;

    internal void MarkSent() => Volatile.Write(ref _sent, 1);

    internal void Answered(int status) => Volatile.Write(ref _status, status);
}