// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// Where a tool stands for the owner: never accepted, accepted as it is now, changed since it was accepted, no longer listed by the
/// server, or unusable (name, description or schema outside the area's limits).
/// </summary>
public enum McpClientToolState
{
    New = 0,
    Accepted = 1,
    Changed = 2,
    Gone = 3,
    Unusable = 4,
}
