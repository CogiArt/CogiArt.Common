// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Jobs;

/// <summary>
/// Where a job stands: running, finished with a result, failed, or cancelled (its token was revoked or the app stopped).
/// </summary>
public enum McpJobState
{
    Running = 0,
    Succeeded = 1,
    Failed = 2,
    Cancelled = 3,
}
