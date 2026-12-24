// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The job a connection's last result named, held by its run: the checked id, the connection as it was then (another address, token or
/// server ends the job), when it was first named and how often it was asked about.
/// </summary>
internal sealed record McpClientJob(Guid JobId, string BaseUrl, DateTime TokenSetUtc, string? AcceptedServerName, DateTime SinceUtc, int Polls);
