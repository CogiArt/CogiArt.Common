// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using System.Text.Json;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// A tool as the owner's tool list shows it: what the server lists now (title, description, schema, hints, fingerprint), its state,
/// the stored and the effective policy, the policy suggested for accepting it (Allowed only for a tool that says it only reads and
/// destroys nothing), the accepted snapshot (null before the first acceptance) and the times. Right after a refresh it also says whether
/// characters were taken out of title or description. <c>OnReadingList</c> says that the program's own list of reading tools of this known
/// app (<see cref="KcMcpClientAppPartner.AllowedTools"/>) names the tool. The app is known when the server gives the partner's name and the
/// connection was made by pairing under the partner's key or leads to this computer; what the server says about the tool never puts it on
/// that list. <c>KnownApp</c> says by the same rule that the tool belongs to a known app, on the list or not: only then may the UI show
/// its own name for the tool.
/// </summary>
public sealed record McpClientToolSummary(
    Guid Id, string Name, string? Title, string Description, JsonElement InputSchema, McpClientToolHints Hints, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolState>))] McpClientToolState State,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy Policy, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy EffectivePolicy,
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy SuggestedPolicy, bool MayBeAllowed,
    string SeenFingerprint, McpClientAcceptedTool? Accepted, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolUnusableReason>))] McpClientToolUnusableReason? UnusableReason, DateTime FirstSeenUtc,
    DateTime LastSeenUtc, DateTime? AcceptedUtc, DateTime? GoneUtc, [property: JsonIgnore] bool HadHiddenCharacters = false,
    bool OnReadingList = false, bool KnownApp = false);
