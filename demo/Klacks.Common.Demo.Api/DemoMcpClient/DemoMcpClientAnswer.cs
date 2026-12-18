// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;

namespace Klacks.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// What the demo's chat stand-in answers: the run (for a later confirmation) and the library's call result.
/// </summary>
public sealed record DemoMcpClientAnswer(Guid RunId, McpClientCallResult Result);
