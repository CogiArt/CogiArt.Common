// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The numbers of the MCP brakes, all windows fixed and opened by their first event. Failed sign-ins per client address: at most
/// <see cref="FailedSignInsPerAddress"/> per window of <see cref="FailureWindowSeconds"/> seconds; a client whose window is full gets 429
/// before its token is read, hashed or looked up. Malformed tokens over all clients: at most <see cref="FailedSignInsGlobal"/> per window;
/// while full, malformed tokens are refused with 429 and well-formed ones still reach the lookup. Failed lookups of well-formed tokens over
/// all clients: at most <see cref="FailedLookupsGlobal"/> per window (default ten times the malformed limit); above it a failing lookup
/// is answered 429 after <see cref="FailedLookupDelayMilliseconds"/> (0 = no delay), a succeeding one is never refused. At most
/// <see cref="MaxTrackedAddresses"/> addresses are counted (a full window is never evicted). Calls of signed-in tokens: at most
/// <see cref="CallsPerToken"/> per token, <see cref="CallsPerOwner"/> over all tokens of one owner and <see cref="CallsGlobal"/> over all
/// tokens per window of <see cref="CallWindowSeconds"/> seconds; one POST carries one JSON-RPC message (the SDK refuses batches), so
/// this counts messages. Jobs: <see cref="JobsPerToken"/> running per token, <see cref="JobsPerOwner"/> per owner,
/// <see cref="JobsPerProcess"/> in the process, <see cref="JobStartsPerTokenPerHour"/> starts per token and hour, a
/// tool call waits at most <see cref="JobWaitMilliseconds"/> milliseconds for its job, a finished job is kept <see cref="JobRetentionMinutes"/>
/// minutes, at most <see cref="MaxRetainedJobs"/> jobs are kept. The call and job limits must nest (<see cref="AreConsistent"/>), so one
/// owner, whatever number of tokens it holds, can never fill the global call window or every job slot (defaults: 60 per token, 120 per
/// owner, 1200 global, above 10 tokens x 60; jobs 1 per token, 1 per owner, 4 per process). In an installation with one owner the
/// per-owner limits are the installation's limits.
/// </summary>
public sealed class KcMcpLimits
{
    private int? _removedJobWaitSeconds;

    public const int DefaultFailedSignInsPerAddress = 20;
    public const int DefaultFailedSignInsGlobal = 200;
    public const int DefaultFailureWindowSeconds = 60;
    public const int LookupCeilingFactor = 10;
    public const int DefaultFailedLookupsGlobal = DefaultFailedSignInsGlobal * LookupCeilingFactor;
    public const int DefaultFailedLookupDelayMilliseconds = 1000;
    public const int DefaultMaxTrackedAddresses = 10_000;
    public const int DefaultCallsPerToken = 60;
    public const int DefaultCallsPerOwner = 120;
    public const int DefaultCallsGlobal = 1200;
    public const int DefaultCallWindowSeconds = 60;
    public const int DefaultJobsPerOwner = 1;
    public const int DefaultJobsPerProcess = 4;
    public const int DefaultJobStartsPerTokenPerHour = 20;
    public const int DefaultJobWaitMilliseconds = 25_000;
    public const int DefaultJobRetentionMinutes = 30;
    public const int DefaultMaxRetainedJobs = 256;
    public const int DefaultJobStopWaitSeconds = 10;
    public const int DefaultMaxResultChars = Tools.McpResultCap.MaxResultChars;

    /// <summary>
    /// The lowest result limit: room for the untrusted-content frame before the data (a notice of up to
    /// <see cref="KcMcpOptions.MaxUntrustedContentNoticeLength"/> characters grows up to six times when JSON escapes it), so a cut
    /// never reaches the frame.
    /// </summary>
    public const int MinResultChars = 8_000;

    public const string JobWaitSecondsRemovedMessage =
        "MCP Limits.JobWaitSeconds was removed: set Limits.JobWaitMilliseconds (configuration key Mcp:Limits:JobWaitMilliseconds; 25 s = 25000) instead.";

    public int FailedSignInsPerAddress { get; set; } = DefaultFailedSignInsPerAddress;

    public int FailedSignInsGlobal { get; set; } = DefaultFailedSignInsGlobal;

    public int FailureWindowSeconds { get; set; } = DefaultFailureWindowSeconds;

    public int FailedLookupsGlobal { get; set; } = DefaultFailedLookupsGlobal;

    public int FailedLookupDelayMilliseconds { get; set; } = DefaultFailedLookupDelayMilliseconds;

    public int MaxTrackedAddresses { get; set; } = DefaultMaxTrackedAddresses;

    public int CallsPerToken { get; set; } = DefaultCallsPerToken;

    public int CallsPerOwner { get; set; } = DefaultCallsPerOwner;

    public int CallsGlobal { get; set; } = DefaultCallsGlobal;

    public int CallWindowSeconds { get; set; } = DefaultCallWindowSeconds;

    public int JobsPerToken { get; set; } = 1;

    public int JobsPerOwner { get; set; } = DefaultJobsPerOwner;

    public int JobsPerProcess { get; set; } = DefaultJobsPerProcess;

    public int JobStartsPerTokenPerHour { get; set; } = DefaultJobStartsPerTokenPerHour;

    /// <summary>How long <c>McpJobRegistry.WaitAsync</c> waits for a job, in milliseconds (default 25 000; was <c>JobWaitSeconds</c>).</summary>
    public int JobWaitMilliseconds { get; set; } = DefaultJobWaitMilliseconds;

    /// <summary>
    /// Removed (2026-12-18): use <see cref="JobWaitMilliseconds"/>. Kept only so that an app which binds an old configuration
    /// (<c>Mcp:Limits:JobWaitSeconds</c>) into the options fails at the start instead of silently getting the default; code that sets it
    /// does not compile.
    /// </summary>
    [Obsolete(JobWaitSecondsRemovedMessage, error: true)]
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public int? JobWaitSeconds
    {
        get => _removedJobWaitSeconds;
        set => _removedJobWaitSeconds = value;
    }

    public int JobRetentionMinutes { get; set; } = DefaultJobRetentionMinutes;

    public int MaxRetainedJobs { get; set; } = DefaultMaxRetainedJobs;

    /// <summary>How long the host's stop waits for cancelled jobs to end (0 = not at all); keep it below the host's shutdown timeout.</summary>
    public int JobStopWaitSeconds { get; set; } = DefaultJobStopWaitSeconds;

    /// <summary>
    /// A tool answer (frame included) longer than this is cut after this many characters, then the fixed notice is appended
    /// (<see cref="Tools.McpResultCap"/>). Default and upper bound <see cref="Tools.McpResultCap.MaxResultChars"/>, lower bound
    /// <see cref="MinResultChars"/>; an app lowers it to keep answers short for the client.
    /// </summary>
    public int MaxResultChars { get; set; } = DefaultMaxResultChars;

    /// <summary>True when every number is greater than zero and <see cref="MaxResultChars"/> lies between <see cref="MinResultChars"/> and the library's cap.</summary>
    public bool AreValid() =>
        new[]
        {
            FailedSignInsPerAddress, FailedSignInsGlobal, FailedLookupsGlobal, FailureWindowSeconds, MaxTrackedAddresses, CallsPerToken,
            CallsPerOwner, CallsGlobal, CallWindowSeconds, JobsPerToken, JobsPerOwner, JobsPerProcess, JobStartsPerTokenPerHour, JobWaitMilliseconds, JobRetentionMinutes, MaxRetainedJobs,
            MaxResultChars,
        }.All(value => value > 0) && FailedLookupDelayMilliseconds >= 0 && JobStopWaitSeconds >= 0
        && MaxResultChars is >= MinResultChars and <= Tools.McpResultCap.MaxResultChars;

    internal bool UsesRemovedJobWaitSeconds() => _removedJobWaitSeconds is not null;

    /// <summary>True when the call and job limits nest: per token &lt;= per owner &lt; global (calls) and per process (jobs).</summary>
    public bool AreConsistent() =>
        CallsPerToken <= CallsPerOwner && CallsPerOwner < CallsGlobal && JobsPerToken <= JobsPerOwner && JobsPerOwner < JobsPerProcess;
}
