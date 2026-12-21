// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// The result of setting a tool's policy: saved, unknown (or another owner's), the tool changed since the owner looked at it, Allowed
/// asked for a tool that does not say it only reads, or the tool is gone or unusable.
/// </summary>
public enum McpClientPolicyOutcome
{
    Saved = 0,
    NotFound = 1,
    ToolChangedMeanwhile = 2,
    PolicyNotAllowed = 3,
    ToolNotAcceptable = 4,
}
