// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// Another app the setup may connect this app to (<see cref="KcMcpClientOptions.AppPartners"/>). Which of its tools the setup switches on
/// is fixed here in the program; whatever else the other app offers stays off until the owner accepts it.
/// </summary>
/// <param name="App">The key of the connection: a lower-case letter, then up to 11 letters or digits</param>
/// <param name="Name">The connection's name in the owner's list</param>
/// <param name="ServerName">The name its MCP server gives (<c>Mcp.ServerName</c> there); another server's tools are never accepted by the setup</param>
/// <param name="Tools">The tools the setup accepts, by their exact names; at least one. They ask before they run.</param>
/// <param name="StaysInside">True when the program knows that the other app passes nothing on, to the internet or to other people: the first
/// pairing then switches "can pass things on" off. What the other app says about its tools never decides this.</param>
/// <param name="AllowedTools">Those of <paramref name="Tools"/> that run without asking once the person said yes to it at the first pairing;
/// the question asked there has to say so. A tool that does not say it only reads asks all the same. Null: every tool asks.</param>
/// <param name="KeepsOnTextChange">True for an app of the same publisher and update: an accepted tool of a connection the setup made keeps
/// its acceptance when only its description changed. The new text then reaches the model without anybody having read it.</param>
public sealed record KcMcpClientAppPartner(
    string App, string Name, string ServerName, IReadOnlyList<string> Tools, bool StaysInside = false, IReadOnlyList<string>? AllowedTools = null,
    bool KeepsOnTextChange = false);
