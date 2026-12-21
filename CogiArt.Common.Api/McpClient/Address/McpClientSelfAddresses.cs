// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Address;

/// <summary>
/// The app's own addresses a connection must never point at: the ports it listens on (a loopback URL on one of them reaches the app
/// itself, also through a wildcard listener) and its own origins (listening addresses and the public origin of the server mode).
/// </summary>
/// <param name="LoopbackPorts">Every port the app listens on</param>
/// <param name="Origins">Every own origin, <c>scheme://host:port</c></param>
public sealed record McpClientSelfAddresses(IReadOnlyCollection<int> LoopbackPorts, IReadOnlyCollection<string> Origins)
{
    public static McpClientSelfAddresses None { get; } = new([], []);
}
