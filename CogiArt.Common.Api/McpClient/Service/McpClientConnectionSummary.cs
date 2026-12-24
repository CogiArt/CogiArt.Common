// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// A connection as the owner's list shows it: never the token, only its last four characters. Next to the server name and version seen
/// at the last check stand the ones the owner accepted tools from; <see cref="ServerChanged"/> is true when the seen name differs (then
/// every tool is off until accepted again). <see cref="ScopesSeen"/> are the scopes the server reported for the token at the last check
/// (null: not reported); information only.
/// <see cref="ReachesOutside"/> is the owner's switch: the other app can pass content to the internet or to other people.
/// <see cref="TokenExpiresUtc"/> is when the other app stops taking the token (null: not known). <see cref="MadeBySetup"/> is true for a
/// connection a setup made and renews; <see cref="TokenRenewedUtc"/> is its last renewal, <see cref="TokenRenewalFailedUtc"/> since when
/// renewing fails (null: it does not).
/// </summary>
public sealed record McpClientConnectionSummary(
    Guid Id, string Key, string Name, string BaseUrl, string DisplaySuffix, DateTime TokenSetUtc, bool Enabled, string? ServerName,
    string? ServerVersion, string? AcceptedServerName, string? AcceptedServerVersion, bool ServerChanged, string? ProtocolVersion,
    IReadOnlyList<string>? ScopesSeen, DateTime? LastCheckedUtc, [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientConnectionStatus>))] McpClientConnectionStatus LastStatus, McpClientToolCounts ToolCounts,
    bool ReachesOutside, DateTime? TokenExpiresUtc, DateTime? TokenRenewedUtc = null, DateTime? TokenRenewalFailedUtc = null,
    bool MadeBySetup = false);
