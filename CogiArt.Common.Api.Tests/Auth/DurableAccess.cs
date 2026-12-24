// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>What an owner's request creates that keeps working after the session that asked for it.</summary>
public enum DurableAccess
{
    McpToken,
    ToolConnection,
}
