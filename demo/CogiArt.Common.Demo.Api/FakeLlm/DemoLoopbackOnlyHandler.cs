// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Demo.Api.FakeLlm;

/// <summary>
/// Lets a request of the LLM area through only to this machine (localhost or a loopback address), so the demo never calls a real
/// provider, also not when the provider discovery probes the catalogue addresses; any other destination fails with
/// <see cref="DemoDestinationRefusedException"/> before a connection is made.
/// </summary>
public sealed class DemoLoopbackOnlyHandler : DelegatingHandler
{
    private const string LocalHostName = "localhost";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        IsLoopback(request.RequestUri)
            ? base.SendAsync(request, cancellationToken)
            : throw new DemoDestinationRefusedException();

    private static bool IsLoopback(Uri? uri) =>
        uri is { IsAbsoluteUri: true }
        && (string.Equals(uri.DnsSafeHost, LocalHostName, StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(uri.DnsSafeHost, out var address) && IPAddress.IsLoopback(address)));
}
