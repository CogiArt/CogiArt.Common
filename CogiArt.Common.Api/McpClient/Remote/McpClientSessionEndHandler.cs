// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Bounds the DELETE that ends a session when the SDK client is disposed: a server that never answers it would otherwise hold the call
/// (the named client has no timeout of its own). Every other request passes unchanged; it runs under its operation's deadline.
/// </summary>
internal sealed class McpClientSessionEndHandler : DelegatingHandler
{
    internal const int SessionEndSeconds = 2;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Delete)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bounded.CancelAfter(TimeSpan.FromSeconds(SessionEndSeconds));
        return await base.SendAsync(request, bounded.Token);
    }
}
