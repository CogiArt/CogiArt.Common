// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Stands in front of a source: it may answer a request with a bare status, or throw, before the source sees it.</summary>
/// <param name="refusal">The status to answer with; null lets the request through</param>
/// <param name="inner">The way to the source</param>
internal sealed class BareRefusalHandler(Func<HttpRequestMessage, HttpStatusCode?> refusal, HttpMessageHandler inner)
    : DelegatingHandler(inner)
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        refusal(request) is { } status
            ? Task.FromResult(new HttpResponseMessage(status))
            : base.SendAsync(request, cancellationToken);
}
