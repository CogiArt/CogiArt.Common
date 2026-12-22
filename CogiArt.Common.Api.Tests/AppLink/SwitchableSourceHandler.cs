// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// Sends the linked app's requests to the source's test server (which serves only local host names), or answers in its place when a test
/// says so.
/// </summary>
internal sealed class SwitchableSourceHandler(HttpMessageHandler source) : DelegatingHandler(source)
{
    internal Func<HttpRequestMessage, HttpResponseMessage>? Instead { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Instead is null ? ToTestServer(request, cancellationToken) : Task.FromResult(Instead(request));

    private Task<HttpResponseMessage> ToTestServer(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Host = "localhost";
        return base.SendAsync(request, cancellationToken);
    }
}
