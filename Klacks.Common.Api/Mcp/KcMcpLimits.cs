// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp;

/// <summary>
/// The numbers of the MCP brakes, all windows fixed and opened by their first event. Failed sign-ins per client address: at most
/// <see cref="FailedSignInsPerAddress"/> per window of <see cref="FailureWindowSeconds"/> seconds; a client whose window is full gets 429
/// before its token is read, hashed or looked up. Malformed tokens over all clients: at most <see cref="FailedSignInsGlobal"/> per window;
/// while full, malformed tokens are refused with 429 and well-formed ones still reach the lookup. Failed lookups of well-formed tokens over
/// all clients: at most <see cref="FailedLookupsGlobal"/> per window (default ten times the malformed limit); above it a failing lookup
/// is answered 429 after <see cref="FailedLookupDelayMilliseconds"/> (0 = no delay), a succeeding one is never refused. At most
/// <see cref="MaxTrackedAddresses"/> addresses are counted (a full window is never evicted). Calls of signed-in tokens: at most
/// <see cref="CallsPerToken"/> per token and <see cref="CallsGlobal"/> over all tokens per window of <see cref="CallWindowSeconds"/>
/// seconds; one POST carries one JSON-RPC message (the SDK refuses batches), so this counts messages. Jobs: <see cref="JobsPerToken"/>
/// running per token, <see cref="JobsPerProcess"/> in the process, <see cref="JobStartsPerTokenPerHour"/> starts per token and hour, a
/// tool call waits at most <see cref="JobWaitSeconds"/> seconds for its job, a finished job is kept <see cref="JobRetentionMinutes"/>
/// minutes, at most <see cref="MaxRetainedJobs"/> jobs are kept.
/// </summary>
public sealed class KcMcpLimits
{
    public const int DefaultFailedSignInsPerAddress = 20;
    public const int DefaultFailedSignInsGlobal = 200;
    public const int DefaultFailureWindowSeconds = 60;
    public const int LookupCeilingFactor = 10;
    public const int DefaultFailedLookupsGlobal = DefaultFailedSignInsGlobal * LookupCeilingFactor;
    public const int DefaultFailedLookupDelayMilliseconds = 1000;
    public const int DefaultMaxTrackedAddresses = 10_000;
    public const int DefaultCallsPerToken = 60;
    public const int DefaultCallsGlobal = 600;
    public const int DefaultCallWindowSeconds = 60;
    public const int DefaultJobsPerProcess = 2;
    public const int DefaultJobStartsPerTokenPerHour = 20;
    public const int DefaultJobWaitSeconds = 25;
    public const int DefaultJobRetentionMinutes = 30;
    public const int DefaultMaxRetainedJobs = 256;

    public int FailedSignInsPerAddress { get; set; } = DefaultFailedSignInsPerAddress;

    public int FailedSignInsGlobal { get; set; } = DefaultFailedSignInsGlobal;

    public int FailureWindowSeconds { get; set; } = DefaultFailureWindowSeconds;

    public int FailedLookupsGlobal { get; set; } = DefaultFailedLookupsGlobal;

    public int FailedLookupDelayMilliseconds { get; set; } = DefaultFailedLookupDelayMilliseconds;

    public int MaxTrackedAddresses { get; set; } = DefaultMaxTrackedAddresses;

    public int CallsPerToken { get; set; } = DefaultCallsPerToken;

    public int CallsGlobal { get; set; } = DefaultCallsGlobal;

    public int CallWindowSeconds { get; set; } = DefaultCallWindowSeconds;

    public int JobsPerToken { get; set; } = 1;

    public int JobsPerProcess { get; set; } = DefaultJobsPerProcess;

    public int JobStartsPerTokenPerHour { get; set; } = DefaultJobStartsPerTokenPerHour;

    public int JobWaitSeconds { get; set; } = DefaultJobWaitSeconds;

    public int JobRetentionMinutes { get; set; } = DefaultJobRetentionMinutes;

    public int MaxRetainedJobs { get; set; } = DefaultMaxRetainedJobs;

    /// <summary>True when every number is greater than zero.</summary>
    public bool AreValid() =>
        new[]
        {
            FailedSignInsPerAddress, FailedSignInsGlobal, FailedLookupsGlobal, FailureWindowSeconds, MaxTrackedAddresses, CallsPerToken, CallsGlobal,
            CallWindowSeconds, JobsPerToken, JobsPerProcess, JobStartsPerTokenPerHour, JobWaitSeconds, JobRetentionMinutes, MaxRetainedJobs,
        }.All(value => value > 0) && FailedLookupDelayMilliseconds >= 0;
}
