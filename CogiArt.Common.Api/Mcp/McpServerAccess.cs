// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Who reaches the MCP route of an app in the server mode (the local mode is this computer anyway): <c>AsRouted</c> leaves it to the
/// proxy and the token, <c>Closed</c> answers 404 to everybody, <c>ThisMachine</c> admits only a request that came over the proxy's
/// Unix socket with a loopback client address (a program of the same server), everybody else gets 404.
/// </summary>
public enum McpServerAccess
{
    AsRouted = 0,
    Closed = 1,
    ThisMachine = 2,
}
