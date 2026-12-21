// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Wraps the body of a tool call's request: the moment the connection starts to write it, the call counts as sent. Headers and length
/// are the wrapped body's; the bytes are written unchanged.
/// </summary>
/// <param name="inner">The SDK's body</param>
/// <param name="state">The call's state that is marked as sent</param>
internal sealed class McpClientSendMarkingContent : HttpContent
{
    private readonly HttpContent _inner;
    private readonly McpClientCallSendState _state;

    internal McpClientSendMarkingContent(HttpContent inner, McpClientCallSendState state)
    {
        _inner = inner;
        _state = state;
        foreach (var header in inner.Headers)
        {
            Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
    }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        _state.MarkSent();
        await _inner.CopyToAsync(stream, cancellationToken);
    }

    protected override bool TryComputeLength(out long length)
    {
        var known = _inner.Headers.ContentLength;
        length = known ?? 0;
        return known is not null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
}