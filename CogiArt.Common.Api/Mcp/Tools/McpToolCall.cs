// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Mcp.Auth;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// One call of a tool: who calls (token, owner, scope) and the arguments the caller sent (untrusted input; the tool checks them).
/// </summary>
/// <param name="Caller">The signed-in token</param>
/// <param name="Arguments">The arguments by name; empty when none were sent</param>
public sealed record McpToolCall(McpCaller Caller, IReadOnlyDictionary<string, JsonElement> Arguments);
