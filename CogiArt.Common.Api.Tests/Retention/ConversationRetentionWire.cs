// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>Sends the linked app's requests to the source's test server, or answers in its place when a test says so.</summary>
internal sealed class ConversationRetentionWire(HttpMessageHandler source) : DelegatingHandler(source)
{
    internal Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Instead { get; set; }

    /// <summary>Runs before a request goes on to the source.</summary>
    internal Func<Task>? Before { get; set; }

    internal System.Collections.Concurrent.ConcurrentQueue<string> Paths { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Paths.Enqueue(request.RequestUri!.AbsolutePath);
        if (Instead is not null)
        {
            return await Instead(request, cancellationToken);
        }

        if (Before is not null)
        {
            await Before();
        }

        request.Headers.Host = "localhost";
        return await base.SendAsync(request, cancellationToken);
    }
}
