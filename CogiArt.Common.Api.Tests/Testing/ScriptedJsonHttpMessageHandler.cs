// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Mime;
using System.Text;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Answers the requests in turn with recorded JSON bodies and keeps the body of every request it received. The last answer repeats
/// when more requests arrive than answers were given.
/// </summary>
/// <param name="answers">The status codes and JSON bodies, one per request, in order</param>
internal sealed class ScriptedJsonHttpMessageHandler(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
{
    private readonly List<string> _requestBodies = [];

    public IReadOnlyList<string> RequestBodies => _requestBodies;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _requestBodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        var (status, body) = answers[Math.Min(_requestBodies.Count, answers.Length) - 1];
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, MediaTypeNames.Application.Json) };
    }
}
