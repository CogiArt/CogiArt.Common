// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The result of one remote operation: the value, or why it failed; and how long it took.
/// </summary>
/// <param name="Value">The value when it succeeded</param>
/// <param name="Failure">Why it failed, or null</param>
/// <param name="DurationMs">Milliseconds from the start until the end</param>
/// <param name="CallMayHaveRun">Only for a failed tool call: its request had begun to go out and no refusal came back (see
/// <see cref="McpClientCallSendState"/>), so the tool may have run</param>
/// <param name="RefusedAtSignIn">Only for a failed tool call: the server answered 401 before the call's request went out, so the token was
/// refused and the tool cannot have run</param>
public sealed record McpClientRemoteResult<T>(T? Value, McpClientRemoteFailure? Failure, int DurationMs, bool CallMayHaveRun = false,
    bool RefusedAtSignIn = false)
    where T : class;
