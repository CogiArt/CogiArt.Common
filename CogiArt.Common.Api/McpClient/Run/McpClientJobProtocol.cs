// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// How a tool says that its work still runs, and the limits of asking again: the answer's <c>status</c> is <c>working</c> and
/// <c>jobId</c> names the job.
/// </summary>
public static class McpClientJobProtocol
{
    public const string JobIdKey = "jobId";
    public const string StatusKey = "status";
    public const string StatusWorking = "working";

    /// <summary>The most questions about one job.</summary>
    public const int MaxPolls = 60;

    /// <summary>The longest time a job is asked about, from the result that named it first.</summary>
    public const int MaxMinutes = 15;
}
