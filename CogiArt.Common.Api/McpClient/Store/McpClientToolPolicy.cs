// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// What the owner allows for one tool: never run it, run it only after the owner confirmed the exact call, or run it without asking
/// (only for a tool that says it only reads). Stored as a small integer: never renumber.
/// </summary>
public enum McpClientToolPolicy : short
{
    Off = 0,
    Confirm = 1,
    Allowed = 2,
}
