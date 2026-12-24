// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Core.Endpoints;

/// <summary>
/// A request of a program on this server: from this computer directly, or through the server's own proxy socket with this computer
/// as the client.
/// </summary>
internal static class KcThisServerRequest
{
    internal static bool Is(HttpContext context) =>
        KcThisComputerRequest.Is(context)
        || (context.Features.Get<KcProxySocketConnection>() is not null && context.Connection.RemoteIpAddress is { } client
            && IPAddress.IsLoopback(client.IsIPv4MappedToIPv6 ? client.MapToIPv4() : client));
}
