// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp;

/// <summary>
/// The numbers of the MCP brakes. Failed sign-ins: at most <see cref="FailedSignInsPerAddress"/> per client address and
/// <see cref="FailedSignInsGlobal"/> over all addresses per window of <see cref="FailureWindowSeconds"/> seconds; once a window is
/// full every request of that address (or every request) is answered 429 before its token is read, hashed or looked up; at most
/// <see cref="MaxTrackedAddresses"/> addresses are counted (a new address while full counts as full). Calls of signed-in tokens: at
/// most <see cref="CallsPerToken"/> per token and <see cref="CallsGlobal"/> over all tokens per window of
/// <see cref="CallWindowSeconds"/> seconds, counted per JSON-RPC message. Jobs: <see cref="JobsPerToken"/> running per token,
/// <see cref="JobsPerProcess"/> in the process, <see cref="JobStartsPerTokenPerHour"/> starts per token and hour, a tool call waits
/// at most <see cref="JobWaitSeconds"/> seconds for its job, a finished job is kept <see cref="JobRetentionMinutes"/> minutes, at
/// most <see cref="MaxRetainedJobs"/> jobs are kept.
/// </summary>
public sealed class KcMcpLimits
{
    public const int DefaultFailedSignInsPerAddress = 20;
    public const int DefaultFailedSignInsGlobal = 200;
    public const int DefaultFailureWindowSeconds = 60;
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
            FailedSignInsPerAddress, FailedSignInsGlobal, FailureWindowSeconds, MaxTrackedAddresses, CallsPerToken, CallsGlobal,
            CallWindowSeconds, JobsPerToken, JobsPerProcess, JobStartsPerTokenPerHour, JobWaitSeconds, JobRetentionMinutes, MaxRetainedJobs,
        }.All(value => value > 0);
}
