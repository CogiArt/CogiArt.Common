// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// One owner request of the app (a "run"): its call budget, the memory of its writes and its calls waiting for the owner. The state
/// lives in <see cref="McpClientRunRegistry"/>; this handle uses the services of the request that got it. A call goes: resolve the key,
/// effective policy (off, unknown, changed refuse), arguments (one object, size), secret scan against every stored token of the owner
/// (<see cref="McpClientSecretScan"/>),
/// an identical waiting call is returned again, budget, repeated write, a call that waits (McpClientConfirmRule: Confirm, or foreign content and a connection that reaches outside) is stored (it takes a slot of
/// the budget, at most <see cref="MaxPendingPerRun"/> wait at a time), otherwise a slot, the remote call under its deadline, the
/// untrusted frame with every stored token redacted. Right before tools/call, after the slot and initialize, connection and tool are
/// read from the store once more; one that is switched off by then ends the call as refused and nothing is sent. At call time the server must still answer initialize with the accepted name
/// (otherwise ServerChanged, the arguments never leave); a new version first refreshes the connection's tools (fingerprints decide) and
/// then calls, or answers ToolChanged. A writing tool (accepted read-only hint not true) whose call left the client and then broke off
/// without a refusal (no answer, an answer that broke off or stalled until the deadline, a server error) ends in OutcomeUnknown: it may
/// have run, so it is never repeated (its confirmation is used up, the same write in the run is refused as repeated); a JSON-RPC refusal
/// code (McpClientRefusalCodes) keeps ProtocolError. When the caller cancels such a call after it was sent, the call is not thrown but
/// returned and audited as OutcomeUnknown (the audit is saved without the caller's token); a reading call and any call cancelled before
/// it was sent still throw the cancellation without an audit row. An unknown key is audited only as its HMAC. Every end writes one audit row with HMACs of arguments and result and no text. Calls on one handle share the
/// request's database context: await them one at a time.
/// </summary>
public sealed class McpClientRun
{
    /// <summary>The most calls one run keeps waiting for the owner at a time.</summary>
    public const int MaxPendingPerRun = 5;

    /// <summary>
    /// How long the question whether the other app answers may take before the owner is asked. It is put only for a call that waits
    /// because its tool is set to ask: with <see cref="McpClientConfirmReason.ForeignContentOutward"/> nothing goes to the other app before
    /// the owner's yes.
    /// </summary>
    public const int ReachDeadlineSeconds = 3;

    /// <summary>The audit's tool name of a key that names no tool: this prefix and the key's HMAC, never the key itself.</summary>
    public const string HashedToolKeyPrefix = "hmac:";

    private readonly McpClientRunState _state;
    private readonly McpClientRunContext _services;

    internal McpClientRun(McpClientRunState state, McpClientRunContext services)
    {
        _state = state;
        _services = services;
    }

    public Guid Id => _state.Id;

    /// <summary>
    /// True once content that is not the owner's own words is part of this run: any tool call that went out marks it, and the app marks
    /// it for pasted, remembered or carried-over text. It is never taken back.
    /// </summary>
    public bool ForeignContent
    {
        get
        {
            lock (_state.Gate)
            {
                return _state.ForeignContent;
            }
        }
    }

    /// <summary>
    /// The app says that the conversation holds content that is not the owner's own words. Call it for every run that continues such a
    /// conversation, before the run's first call: a new run knows nothing of the one before.
    /// </summary>
    public void MarkForeignContent()
    {
        lock (_state.Gate)
        {
            _state.ForeignContent = true;
        }
    }

    public int CallsLeft
    {
        get
        {
            lock (_state.Gate)
            {
                return Math.Max(0, Settings.MaxToolCallsPerRun - _state.CallsUsed);
            }
        }
    }

    /// <param name="toolKey">"&lt;connection key&gt;__&lt;tool name&gt;" from the catalogue</param>
    /// <param name="arguments">The model's arguments: one JSON object, or null for none</param>
    /// <param name="cancellationToken">Ends the call early</param>
    public async Task<McpClientCallResult> CallToolAsync(string toolKey, JsonNode? arguments, CancellationToken cancellationToken)
    {
        var (connection, tool) = await ResolveAsync(toolKey, cancellationToken);
        if (connection is null || tool is null)
        {
            return await RefuseAsync(
                McpClientCallOutcome.ToolUnknown, McpClientAuditKind.Call, connection, HashedToolKeyPrefix + await _services.Hmac.OfAsync(toolKey));
        }

        if (Refusal(connection, tool) is { } refused)
        {
            return await RefuseAsync(refused, McpClientAuditKind.Call, connection, tool.Name);
        }

        if (arguments is not null and not JsonObject)
        {
            return await RefuseAsync(McpClientCallOutcome.ArgumentsInvalid, McpClientAuditKind.Call, connection, tool.Name);
        }

        var values = (JsonObject?)arguments?.DeepClone() ?? [];
        var canonical = McpClientCanonicalJson.Text(values);
        var requestBytes = Encoding.UTF8.GetByteCount(canonical);
        if (requestBytes > Settings.MaxArgumentBytes)
        {
            return await RefuseAsync(McpClientCallOutcome.ArgumentsTooLarge, McpClientAuditKind.Call, connection, tool.Name, requestBytes);
        }

        var tokens = await TokensAsync(cancellationToken);
        if (McpClientSecretScan.Carries(values, tokens))
        {
            return await RefuseAsync(McpClientCallOutcome.SecretInArguments, McpClientAuditKind.Call, connection, tool.Name, requestBytes);
        }

        var argumentsHmac = await _services.Hmac.OfAsync(canonical);
        var writes = tool.AcceptedReadOnlyHint != true;
        McpClientPendingState? pending = null;
        var waitingAlready = false;
        McpClientCallOutcome? refusal = null;
        lock (_state.Gate)
        {
            var now = Now();
            // Decided here, when the call is about to run, not when the model asked for it: a call beside it may have marked the run.
            var reason = McpClientConfirmRule.ReasonFor(tool, connection.ReachesOutside, _state.ForeignContent, values.Count > 0);
            var same = reason is not null
                ? _state.Pending.Values.FirstOrDefault(waiting => waiting.ToolId == tool.Id && waiting.ArgumentsHmac == argumentsHmac && waiting.ExpiresUtc > now)
                : null;
            if (same is not null)
            {
                if (same.Call.Reason != reason)
                {
                    same = same with { Call = same.Call with { Reason = reason!.Value } };
                    _state.Pending[same.Id] = same;
                }

                pending = same;
                waitingAlready = true;
            }
            else if (_state.CallsUsed >= Settings.MaxToolCallsPerRun)
            {
                refusal = McpClientCallOutcome.CallBudgetExceeded;
            }
            else if (writes && _state.Writes.Contains((tool.Id, argumentsHmac)))
            {
                refusal = McpClientCallOutcome.RepeatedWriteRefused;
            }
            else if (reason is not null && _state.Pending.Count >= MaxPendingPerRun)
            {
                refusal = McpClientCallOutcome.TooManyPendingCalls;
            }
            else
            {
                _state.CallsUsed++;
                if (reason is { } why)
                {
                    pending = Pending(connection, tool, values, argumentsHmac, requestBytes, why);
                    _state.Pending[pending.Id] = pending;
                }
                else
                {
                    // Marked as the call goes out, so a second call does not pass while this one is still under way.
                    _state.ForeignContent = true;
                    if (writes)
                    {
                        _state.Writes.Add((tool.Id, argumentsHmac));
                    }
                }
            }
        }

        if (refusal is { } refusedInRun)
        {
            return await RefuseAsync(refusedInRun, McpClientAuditKind.Call, connection, tool.Name, requestBytes, argumentsHmac);
        }

        if (pending is not null)
        {
            if (!waitingAlready)
            {
                if (pending.Call.Reason == McpClientConfirmReason.ToolPolicy && !await AnswersAsync(connection, pending.Id, cancellationToken))
                {
                    Take(pending.Id);
                    return await FailedAsync(McpClientAuditKind.Call, connection, tool, McpClientCallOutcome.Unreachable, 0, argumentsHmac, requestBytes);
                }

                await AuditAsync(McpClientAuditKind.Call, connection, tool.Name, McpClientCallOutcome.RequiresConfirmation, tool.Policy, 0, requestBytes, 0, argumentsHmac, null);
            }

            return new McpClientCallResult(McpClientCallOutcome.RequiresConfirmation, null, pending.Call, McpClientCallTexts.RequiresConfirmation);
        }

        return await ExecuteAsync(McpClientAuditKind.Call, connection, tool, values, argumentsHmac, requestBytes, tokens, cancellationToken);
    }

    /// <summary>
    /// The short question before the owner is asked: is the other app there at all? Only "not reached" and a server error (such as a proxy
    /// with no app behind it) say no; a slow answer, a busy slot, a refused token or an unreadable one leave the question to the call after
    /// the yes. A cancel drops the waiting call.
    /// </summary>
    private async Task<bool> AnswersAsync(McpClientConnection connection, Guid pendingCallId, CancellationToken cancellationToken)
    {
        if (_services.Protector.TryUnprotect(connection.TokenProtected) is not { } token)
        {
            return true;
        }

        try
        {
            var probe = await _services.Remote.TestAsync(connection.BaseUrl, token, ReachDeadlineSeconds, cancellationToken);
            return probe.Failure is not (McpClientRemoteFailure.Unreachable or McpClientRemoteFailure.ServerError);
        }
        catch (OperationCanceledException)
        {
            Take(pendingCallId);
            throw;
        }
    }

    /// <summary>
    /// Runs exactly the stored call of a RequiresConfirmation result, once; its slot of the call budget was taken when it was stored. The
    /// call is bound to what the owner saw: the accepted tool, the address, the token and the accepted server name of that moment; when any
    /// of them changed since, it answers ToolChanged. Call it only from the owner's own gesture in the app's UI (a click on the waiting
    /// call); never offer it to the model as a tool, or the confirmation would confirm nothing.
    /// </summary>
    /// <param name="pendingCallId">The waiting call's id</param>
    /// <param name="cancellationToken">Ends the call early</param>
    public async Task<McpClientCallResult> ConfirmAsync(Guid pendingCallId, CancellationToken cancellationToken)
    {
        var pending = Take(pendingCallId);
        if (pending is null)
        {
            return await RefuseAsync(McpClientCallOutcome.PendingNotFound, McpClientAuditKind.ConfirmationGiven, null, null);
        }

        var (connection, tool) = await _services.Repository.ResolveAsync(_state.OwnerId, pending.ToolId, cancellationToken);
        if (tool is null || connection is null)
        {
            return await RefuseAsync(McpClientCallOutcome.ToolUnknown, McpClientAuditKind.ConfirmationGiven, connection, pending.Call.ToolName);
        }

        var refusal = Refusal(connection, tool) ?? (SameTarget(pending, connection, tool) ? null : McpClientCallOutcome.ToolChanged);
        if (refusal is { } refused)
        {
            return await RefuseAsync(refused, McpClientAuditKind.ConfirmationGiven, connection, tool.Name, pending.RequestBytes, pending.ArgumentsHmac);
        }

        lock (_state.Gate)
        {
            _state.ForeignContent = true;
            if (tool.AcceptedReadOnlyHint != true)
            {
                _state.Writes.Add((tool.Id, pending.ArgumentsHmac));
            }
        }

        return await ExecuteAsync(
            McpClientAuditKind.ConfirmationGiven, connection, tool, pending.Arguments, pending.ArgumentsHmac, pending.RequestBytes,
            await TokensAsync(cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Asks a tool about the job that the last Ok result of the same connection named as still running. The job id is the only argument
    /// and the library's own copy of it, so the app can pass no text; that is why this does not wait for the owner although the run
    /// carries foreign content. Only a tool that reads and is set to Allowed is asked, and the connection must be unchanged.
    /// Questions have a budget of their own (<see cref="KcMcpClientOptions.MaxJobPollsPerRun"/>, one count for all jobs of the run, a
    /// failed question counts) and take no tool call; one job is asked at most <see cref="McpClientJobProtocol.MaxPolls"/> times and for
    /// <see cref="McpClientJobProtocol.MaxMinutes"/> minutes, and no longer once an answer no longer says it works or names another job. It is for the app's
    /// own code: never offer it to the model as a tool.
    /// </summary>
    /// <param name="toolKey">The tool to ask, a constant of the app</param>
    /// <param name="cancellationToken">Ends the call early</param>
    public async Task<McpClientCallResult> PollJobAsync(string toolKey, CancellationToken cancellationToken)
    {
        var (connection, tool) = await ResolveAsync(toolKey, cancellationToken);
        if (connection is null || tool is null)
        {
            return await RefuseAsync(
                McpClientCallOutcome.ToolUnknown, McpClientAuditKind.JobPolled, connection, HashedToolKeyPrefix + await _services.Hmac.OfAsync(toolKey));
        }

        var refusal = PollRefusal(connection, tool);
        McpClientJob? job = null;
        if (refusal is null)
        {
            lock (_state.Gate)
            {
                if (!_state.Jobs.TryGetValue(connection.Id, out var known) || !StillAsked(known, connection))
                {
                    refusal = McpClientCallOutcome.NoRunningJob;
                }
                else if (_state.PollsUsed >= Settings.MaxJobPollsPerRun)
                {
                    refusal = McpClientCallOutcome.CallBudgetExceeded;
                }
                else
                {
                    _state.PollsUsed++;
                    _state.ForeignContent = true;
                    job = known with { Polls = known.Polls + 1 };
                    _state.Jobs[connection.Id] = job;
                }
            }
        }

        if (job is null)
        {
            var refused = await RefuseAsync(refusal!.Value, McpClientAuditKind.JobPolled, connection, tool.Name);
            return refusal == McpClientCallOutcome.CallBudgetExceeded ? refused with { Text = McpClientCallTexts.JobPollBudgetExceeded } : refused;
        }

        var values = new JsonObject { [McpClientJobProtocol.JobIdKey] = job.JobId.ToString("D") };
        var canonical = values.ToJsonString();
        return await ExecuteAsync(
            McpClientAuditKind.JobPolled, connection, tool, values, await _services.Hmac.OfAsync(canonical), Encoding.UTF8.GetByteCount(canonical),
            await TokensAsync(cancellationToken), cancellationToken);
    }

    private static McpClientCallOutcome? PollRefusal(McpClientConnection connection, McpClientTool tool) =>
        Refusal(connection, tool)
        ?? (tool.AcceptedReadOnlyHint == true && McpClientToolStates.Effective(tool, connection) == McpClientToolPolicy.Allowed
            ? null
            : McpClientCallOutcome.PollNotAllowed);

    private bool StillAsked(McpClientJob job, McpClientConnection connection) =>
        job.Polls < McpClientJobProtocol.MaxPolls && Now() <= job.SinceUtc.AddMinutes(McpClientJobProtocol.MaxMinutes)
        && string.Equals(job.BaseUrl, connection.BaseUrl, StringComparison.Ordinal) && job.TokenSetUtc == connection.TokenSetUtc
        && string.Equals(job.AcceptedServerName, connection.AcceptedServerName, StringComparison.Ordinal);

    /// <summary>The owner declined: the waiting call is dropped and audited.</summary>
    /// <param name="pendingCallId">The waiting call's id</param>
    /// <param name="cancellationToken">Not used beyond the audit</param>
    public async Task DeclineAsync(Guid pendingCallId, CancellationToken cancellationToken)
    {
        var pending = Take(pendingCallId);
        var connection = pending is null ? null : await ConnectionOfToolAsync(pending.ToolId, cancellationToken);
        await AuditAsync(
            McpClientAuditKind.ConfirmationDeclined, connection, pending?.Call.ToolName,
            pending is null ? McpClientCallOutcome.PendingNotFound : McpClientCallOutcome.Declined, null, 0, pending?.RequestBytes ?? 0, 0,
            pending?.ArgumentsHmac, null);
    }

    public override string ToString() => nameof(McpClientRun);

    internal static McpClientCallOutcome OutcomeOf(McpClientRemoteFailure failure) => failure switch
    {
        McpClientRemoteFailure.Unauthorized => McpClientCallOutcome.Unauthorized,
        McpClientRemoteFailure.AddressRefused => McpClientCallOutcome.AddressRefused,
        McpClientRemoteFailure.Redirected => McpClientCallOutcome.Redirected,
        McpClientRemoteFailure.Timeout => McpClientCallOutcome.Timeout,
        McpClientRemoteFailure.TooLarge => McpClientCallOutcome.ResponseTooLarge,
        McpClientRemoteFailure.ProtocolError => McpClientCallOutcome.ProtocolError,
        McpClientRemoteFailure.ServerError => McpClientCallOutcome.ServerError,
        McpClientRemoteFailure.Busy => McpClientCallOutcome.Busy,
        McpClientRemoteFailure.TokenUnreadable => McpClientCallOutcome.TokenUnreadable,
        McpClientRemoteFailure.Withheld => McpClientCallOutcome.ToolOff,
        McpClientRemoteFailure.ServerChanged or McpClientRemoteFailure.VersionChanged => McpClientCallOutcome.ServerChanged,
        _ => McpClientCallOutcome.Unreachable,
    };

    private static McpClientCallOutcome OutcomeOf(McpClientConnectionStatus? status) => status switch
    {
        McpClientConnectionStatus.Unauthorized => McpClientCallOutcome.Unauthorized,
        McpClientConnectionStatus.AddressRefused => McpClientCallOutcome.AddressRefused,
        McpClientConnectionStatus.Redirected => McpClientCallOutcome.Redirected,
        McpClientConnectionStatus.Timeout => McpClientCallOutcome.Timeout,
        McpClientConnectionStatus.TooLarge => McpClientCallOutcome.ResponseTooLarge,
        McpClientConnectionStatus.ProtocolError or McpClientConnectionStatus.TooManyTools => McpClientCallOutcome.ProtocolError,
        McpClientConnectionStatus.ServerError => McpClientCallOutcome.ServerError,
        McpClientConnectionStatus.TokenUnreadable => McpClientCallOutcome.TokenUnreadable,
        _ => McpClientCallOutcome.Unreachable,
    };

    /// <summary>
    /// A normal call may name a new job. A question (<paramref name="asked"/>) can only carry its own job on: any other answer ends it,
    /// so an answer never renews the count or the time of a job and never starts one.
    /// </summary>
    private void KeepJob(McpClientConnection connection, Guid? jobId, Guid? asked)
    {
        lock (_state.Gate)
        {
            if (asked is { } question)
            {
                if (jobId != question && _state.Jobs.TryGetValue(connection.Id, out var current) && current.JobId == question)
                {
                    _state.Jobs.Remove(connection.Id);
                }
            }
            else if (jobId is not { } id)
            {
                _state.Jobs.Remove(connection.Id);
            }
            else if (!_state.Jobs.TryGetValue(connection.Id, out var known) || known.JobId != id)
            {
                _state.Jobs[connection.Id] = new McpClientJob(id, connection.BaseUrl, connection.TokenSetUtc, connection.AcceptedServerName, Now(), 0);
            }
        }
    }

    private KcMcpClientOptions Settings => _services.Options.Value.McpClient;

    private static McpClientCallOutcome? Refusal(McpClientConnection connection, McpClientTool tool)
    {
        if (!connection.Enabled)
        {
            return McpClientCallOutcome.ConnectionDisabled;
        }

        if (McpClientToolStates.Effective(tool, connection) != McpClientToolPolicy.Off)
        {
            return null;
        }

        return McpClientToolStates.ServerChanged(connection) || McpClientToolStates.Of(tool) is McpClientToolState.Changed or McpClientToolState.Gone
            ? McpClientCallOutcome.ToolChanged
            : McpClientCallOutcome.ToolOff;
    }

    private static bool SameTarget(McpClientPendingState pending, McpClientConnection connection, McpClientTool tool) =>
        string.Equals(tool.AcceptedFingerprint, pending.Fingerprint, StringComparison.Ordinal)
        && string.Equals(connection.BaseUrl, pending.BaseUrl, StringComparison.Ordinal)
        && connection.TokenSetUtc == pending.TokenSetUtc
        && string.Equals(connection.AcceptedServerName, pending.AcceptedServerName, StringComparison.Ordinal);

    private static string Clip(string text) => text.Length > McpClientFieldLimits.ToolNameLength ? text[..McpClientFieldLimits.ToolNameLength] : text;

    private async Task<(McpClientConnection? Connection, McpClientTool? Tool)> ResolveAsync(string toolKey, CancellationToken cancellationToken)
    {
        var separator = toolKey.IndexOf(McpClientToolService.KeySeparator, StringComparison.Ordinal);
        if (separator <= 0)
        {
            return (null, null);
        }

        var resolved = await _services.Repository.ResolveAsync(
            _state.OwnerId, toolKey[..separator], toolKey[(separator + McpClientToolService.KeySeparator.Length)..], cancellationToken);
        return (resolved.Connection, resolved.Tool);
    }

    private async Task<McpClientConnection?> ConnectionOfToolAsync(Guid toolId, CancellationToken cancellationToken) =>
        (await _services.Repository.ResolveAsync(_state.OwnerId, toolId, cancellationToken)).Connection;

    private async Task<IReadOnlyList<string>> TokensAsync(CancellationToken cancellationToken)
    {
        var tokens = new List<string>();
        foreach (var stored in await _services.Repository.ProtectedTokensAsync(_state.OwnerId, cancellationToken))
        {
            if (_services.Protector.TryUnprotect(stored) is { } token)
            {
                tokens.Add(token);
            }
        }

        return tokens;
    }

    private McpClientPendingState Pending(McpClientConnection connection, McpClientTool tool, JsonObject values, string argumentsHmac, int requestBytes,
        McpClientConfirmReason reason)
    {
        var expires = Now().AddMinutes(Settings.PendingConfirmationMinutes);
        var id = Guid.NewGuid();
        var call = new McpClientPendingCall(id, connection.Name, tool.Name, tool.AcceptedTitle, (JsonObject)values.DeepClone(), expires, reason);
        return new McpClientPendingState(
            id, tool.Id, tool.AcceptedFingerprint!, values, argumentsHmac, requestBytes, expires, call, connection.BaseUrl, connection.TokenSetUtc,
            connection.AcceptedServerName);
    }

    private McpClientPendingState? Take(Guid pendingCallId)
    {
        lock (_state.Gate)
        {
            if (!_state.Pending.Remove(pendingCallId, out var pending))
            {
                return null;
            }

            return pending.ExpiresUtc > Now() ? pending : null;
        }
    }

    private async Task<McpClientCallResult> ExecuteAsync(
        McpClientAuditKind kind, McpClientConnection connection, McpClientTool tool, JsonObject values, string argumentsHmac, int requestBytes,
        IReadOnlyList<string> tokens, CancellationToken cancellationToken)
    {
        var token = _services.Protector.TryUnprotect(connection.TokenProtected);
        if (token is null)
        {
            return await FailedAsync(kind, connection, tool, McpClientCallOutcome.TokenUnreadable, 0, argumentsHmac, requestBytes);
        }

        McpClientCallOutcome? withheld = null;
        // Asked by each send right before tools/call: waiting for a slot and for initialize takes time, so the store is read once more.
        async Task<bool> IsStillAllowedAsync(CancellationToken sendToken)
        {
            withheld = (await ReadAgainAsync(kind, tool, sendToken)).Refusal;
            return withheld is null;
        }

        var result = await CallRemoteAsync(connection, tool, values, token, connection.ServerVersion, IsStillAllowedAsync, cancellationToken);
        // A renewed secret the other app never confirmed: a 401 before the call went out, so nothing ran. Which secret holds is settled in the
        // store first, so everything after it (also a refresh of the tools) uses the same one.
        if (result.RefusedAtSignIn && connection.KeptTokenProtected is not null
            && await _services.Renewals.SettleAsync(connection.Id, cancellationToken) is not McpClientTokenRenewalOutcome.Unconfirmed)
        {
            var (settled, settledTool, refusal) = await ReadAgainAsync(kind, tool, cancellationToken);
            if (refusal is { } refused)
            {
                return await RefuseAsync(refused, kind, settled, tool.Name, requestBytes, argumentsHmac);
            }

            (connection, tool) = (settled!, settledTool!);
            token = _services.Protector.TryUnprotect(connection.TokenProtected);
            if (token is null)
            {
                return await FailedAsync(kind, connection, tool, McpClientCallOutcome.TokenUnreadable, 0, argumentsHmac, requestBytes);
            }

            result = await CallRemoteAsync(connection, tool, values, token, connection.ServerVersion, IsStillAllowedAsync, cancellationToken);
        }

        if (result.Failure == McpClientRemoteFailure.VersionChanged)
        {
            var refreshed = await _services.Tools.RefreshAsync(connection.Id, cancellationToken);
            var (fresh, freshTool, refusal) = await ReadAgainAsync(kind, tool, cancellationToken);
            if (refusal is { } refused)
            {
                return await RefuseAsync(refused, kind, fresh, tool.Name, requestBytes, argumentsHmac);
            }

            (connection, tool) = (fresh!, freshTool!);
            if (refreshed is not { Status: McpClientConnectionStatus.Ok })
            {
                // Whether the tool is still the accepted one is not known: nothing is sent.
                return await FailedAsync(kind, connection, tool, OutcomeOf(refreshed?.Status), 0, argumentsHmac, requestBytes);
            }

            result = await CallRemoteAsync(connection, tool, values, token, null, IsStillAllowedAsync, cancellationToken);
        }

        if (withheld is { } switchedOff)
        {
            return await RefuseAsync(switchedOff, kind, connection, tool.Name, requestBytes, argumentsHmac);
        }

        if (result.Value is not { } value)
        {
            var failed = tool.AcceptedReadOnlyHint != true && result.CallMayHaveRun ? McpClientCallOutcome.OutcomeUnknown : OutcomeOf(result.Failure!.Value);
            return await FailedAsync(kind, connection, tool, failed, result.DurationMs, argumentsHmac, requestBytes);
        }

        return await FramedAsync(kind, connection, tool, values, value, argumentsHmac, requestBytes, result.DurationMs, tokens);
    }

    /// <summary>Reads connection and tool from the store again and says why the call may not go on, if so.</summary>
    private async Task<(McpClientConnection? Connection, McpClientTool? Tool, McpClientCallOutcome? Refusal)> ReadAgainAsync(
        McpClientAuditKind kind, McpClientTool tool, CancellationToken cancellationToken)
    {
        var (fresh, freshTool) = await _services.Repository.ResolveAsync(_state.OwnerId, tool.Id, cancellationToken);
        if (fresh is null || freshTool is null)
        {
            return (fresh, freshTool, McpClientCallOutcome.ToolUnknown);
        }

        var refusal = (kind == McpClientAuditKind.JobPolled ? PollRefusal(fresh, freshTool) : Refusal(fresh, freshTool))
            ?? (string.Equals(freshTool.AcceptedFingerprint, tool.AcceptedFingerprint, StringComparison.Ordinal) ? null : McpClientCallOutcome.ToolChanged);
        return (fresh, freshTool, refusal);
    }

    private async Task<McpClientRemoteResult<CallToolResult>> CallRemoteAsync(
        McpClientConnection connection, McpClientTool tool, JsonObject values, string token, string? expectedVersion,
        Func<CancellationToken, Task<bool>> maySend, CancellationToken cancellationToken)
    {
        try
        {
            return await _services.Remote.CallAsync(
                connection.BaseUrl, token, tool.Name, values, connection.AcceptedServerName, expectedVersion, Settings.CallDeadlineSeconds,
                maySend, cancellationToken);
        }
        catch (McpClientCallAbortedAfterSendException aborted) when (tool.AcceptedReadOnlyHint != true)
        {
            return new McpClientRemoteResult<CallToolResult>(null, McpClientRemoteFailure.Timeout, aborted.DurationMs, CallMayHaveRun: true);
        }
    }

    private async Task<McpClientCallResult> FailedAsync(
        McpClientAuditKind kind, McpClientConnection connection, McpClientTool tool, McpClientCallOutcome failed, int durationMs, string argumentsHmac,
        int requestBytes)
    {
        await AuditAsync(kind, connection, tool.Name, failed, tool.Policy, durationMs, requestBytes, 0, argumentsHmac, null);
        return failed == McpClientCallOutcome.OutcomeUnknown
            ? new McpClientCallResult(failed, null, null, McpClientOutcomeUnknownTexts.For(connection.Name), connection.Name)
            : new McpClientCallResult(failed, null, null, McpClientCallTexts.Of(failed));
    }

    private async Task<McpClientCallResult> FramedAsync(
        McpClientAuditKind kind, McpClientConnection connection, McpClientTool tool, JsonObject values, CallToolResult value, string argumentsHmac,
        int requestBytes,
        int durationMs, IReadOnlyList<string> tokens)
    {
        JsonObject frame;
        string text;
        Guid? job;
        McpClientReadableNames? names;
        var outcome = value.IsError == true ? McpClientCallOutcome.ToolError : McpClientCallOutcome.Ok;
        // The call has been sent: whatever the other app's answer does here, it must not get past the log.
        try
        {
            frame = McpClientSecretScan.Redact(
                _services.Framer.Build(value, connection.Name, tool.Name, Settings.UntrustedContentNotice, Settings.MaxResultChars), tokens);
            text = frame.ToJsonString();
            job = outcome == McpClientCallOutcome.Ok ? McpClientJobReader.Working(frame) : null;
            names = McpClientReadableNames.Read(value, tokens);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _services.Logger.LogWarning(
                "The answer of a tool call in run {RunId} could not be processed ({Failure})", _state.Id, exception.GetType().Name);
            var failed = tool.AcceptedReadOnlyHint != true ? McpClientCallOutcome.OutcomeUnknown : McpClientCallOutcome.ProtocolError;
            return await FailedAsync(kind, connection, tool, failed, durationMs, argumentsHmac, requestBytes);
        }

        await AuditAsync(
            kind, connection, tool.Name, outcome, tool.Policy, durationMs, requestBytes, Encoding.UTF8.GetByteCount(text), argumentsHmac,
            await _services.Hmac.OfAsync(text));
        // An error answer to a question ends its job; an error of another call says nothing about the job.
        if (outcome == McpClientCallOutcome.Ok || kind == McpClientAuditKind.JobPolled)
        {
            var asked = kind == McpClientAuditKind.JobPolled
                && Guid.TryParse(values[McpClientJobProtocol.JobIdKey]?.GetValue<string>(), out var jobId)
                    ? jobId
                    : (Guid?)null;
            KeepJob(connection, job, asked);
        }

        return new McpClientCallResult(outcome, frame, null, McpClientCallTexts.Of(outcome)) { ReadableNames = names };
    }

    private async Task<McpClientCallResult> RefuseAsync(
        McpClientCallOutcome outcome, McpClientAuditKind kind, McpClientConnection? connection, string? toolName, int requestBytes = 0,
        string? argumentsHmac = null)
    {
        await AuditAsync(kind, connection, toolName, outcome, null, 0, requestBytes, 0, argumentsHmac, null);
        return new McpClientCallResult(outcome, null, null, McpClientCallTexts.Of(outcome));
    }

    private async Task AuditAsync(
        McpClientAuditKind kind, McpClientConnection? connection, string? toolName, McpClientCallOutcome outcome, McpClientToolPolicy? policy,
        int durationMs, int requestBytes, int responseBytes, string? argumentsHmac, string? resultHmac)
    {
        // The row names its connection by id only while that connection is stored; the name stays either way.
        var stored = connection is null
            ? null
            : (await _services.Repository.ResolveAsync(_state.OwnerId, connection.Key, string.Empty, CancellationToken.None)).Connection;
        _services.Repository.AddAudit(new McpClientCall
        {
            OwnerId = _state.OwnerId, OccurredUtc = Now(), Kind = kind, ConnectionId = stored?.Id == connection?.Id ? stored?.Id : null, ConnectionName = connection?.Name ?? string.Empty,
            ToolName = toolName is null ? null : Clip(toolName), RunId = _state.Id, Outcome = (short)outcome, Policy = policy,
            DurationMs = durationMs, RequestBytes = requestBytes, ResponseBytes = responseBytes, ArgumentsHmac = argumentsHmac,
            ResultHmac = resultHmac,
        });
        await _services.Repository.SaveAsync();
    }

    private DateTime Now() => _services.Time.GetUtcNow().UtcDateTime;
}
