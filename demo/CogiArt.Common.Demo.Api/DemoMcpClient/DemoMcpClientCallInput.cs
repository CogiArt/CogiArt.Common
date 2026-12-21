// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// The demo's stand-in for a model's tool call: the run (null starts a new one), the tool key from the catalogue and the arguments.
/// </summary>
public sealed record DemoMcpClientCallInput(Guid? RunId, string ToolKey, JsonNode? Arguments);
