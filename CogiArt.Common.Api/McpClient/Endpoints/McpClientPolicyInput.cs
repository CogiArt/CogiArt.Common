// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Endpoints;

/// <summary>
/// A tool's new policy and the fingerprint of the tool as the owner saw it (needed for Confirm and Allowed).
/// </summary>
public sealed record McpClientPolicyInput(
    [property: JsonConverter(typeof(JsonStringEnumConverter<McpClientToolPolicy>))] McpClientToolPolicy Policy, string? Fingerprint);
