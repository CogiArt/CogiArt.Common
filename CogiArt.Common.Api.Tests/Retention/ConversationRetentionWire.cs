// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>Sends the linked app's requests to the source's test server, or answers in its place when a test says so.</summary>
internal sealed class ConversationRetentionWire(HttpMessageHandler source) : DelegatingHandler(source)
{
    internal Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Instead { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Instead is not null)
        {
            return Instead(request, cancellationToken);
        }

        request.Headers.Host = "localhost";
        return base.SendAsync(request, cancellationToken);
    }
}
