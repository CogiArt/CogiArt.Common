// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// Handler of the model client that lets no answer grow past the cap: an answer that announces a larger length is refused at once,
/// every other body is handed on through <see cref="SizeCappedContent"/>, whose stream fails with
/// <see cref="LlmResponseTooLargeException"/> at the first byte over the cap. So a buffered read, an error body and a stream that is
/// read line by line all end the same way, and a stream is aborted instead of drained. The answer is never logged.
/// </summary>
/// <param name="maxBytes">The most bytes an answer may carry</param>
public sealed class ResponseSizeCapHandler(int maxBytes) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            response.Dispose();
            throw new LlmResponseTooLargeException();
        }

        response.Content = new SizeCappedContent(response.Content, maxBytes);
        return response;
    }
}
