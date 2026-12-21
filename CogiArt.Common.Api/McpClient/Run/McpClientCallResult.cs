// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The end of one tool call of a run.
/// </summary>
/// <param name="Outcome">What happened</param>
/// <param name="Content">The untrusted frame around the server's content, only for Ok and ToolError</param>
/// <param name="Pending">The waiting call, only for RequiresConfirmation</param>
/// <param name="Text">The library's fixed English text of the outcome (never text of the server); for OutcomeUnknown it names the connection</param>
/// <param name="ConnectionName">The connection's name, only for OutcomeUnknown: the parameter of the fixed notice in the app's language
/// (<see cref="McpClientOutcomeUnknownTexts"/>, UI key <c>mcp-client.call.outcome-unknown</c>)</param>
public sealed record McpClientCallResult(
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientCallOutcome>))] McpClientCallOutcome Outcome, JsonObject? Content, McpClientPendingCall? Pending, string Text,
    string? ConnectionName = null);
