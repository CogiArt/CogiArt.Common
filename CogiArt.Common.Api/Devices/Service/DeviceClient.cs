// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// What the server knows about the caller of a Devices request: its address, the browser origin it sent and the origin of this server as
/// the client should see it.
/// </summary>
/// <param name="Ip">The client address, or null when unknown</param>
/// <param name="Origin">The <c>Origin</c> header, or null (a native client sends none)</param>
/// <param name="ServerOrigin">The public origin in the server mode, the request's own origin in the local mode</param>
public sealed record DeviceClient(string? Ip, string? Origin, string ServerOrigin);
