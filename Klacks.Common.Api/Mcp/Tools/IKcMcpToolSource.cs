// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// A set of app tools that is only known when the app's services exist (for example one tool per entry of a catalogue the app builds
/// from its own registrations). Registered with <c>AddKlacksCommonMcpToolSource&lt;T&gt;()</c> (scoped); its tools are offered, called
/// and checked at start exactly like tools registered one by one with <c>AddKlacksCommonMcpTool&lt;T&gt;()</c>. The list must be the
/// same for every scope of one process, because the start check reads it once.
/// </summary>
public interface IKcMcpToolSource
{
    IReadOnlyList<IKcMcpTool> Tools { get; }
}
