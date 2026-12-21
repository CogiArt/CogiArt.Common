// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// The body of an answer read through <see cref="SizeCappedStream"/>, with the headers of the original body.
/// </summary>
/// <param name="inner">The original body</param>
/// <param name="maxBytes">The most bytes that may be read</param>
internal sealed class SizeCappedContent : HttpContent
{
    private readonly HttpContent _inner;
    private readonly int _maxBytes;

    internal SizeCappedContent(HttpContent inner, int maxBytes)
    {
        _inner = inner;
        _maxBytes = maxBytes;
        foreach (var header in inner.Headers)
        {
            Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
    }

    protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
        new SizeCappedStream(await _inner.ReadAsStreamAsync(cancellationToken), _maxBytes);

    protected override Task<Stream> CreateContentReadStreamAsync() => CreateContentReadStreamAsync(CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
        SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        await using var source = await CreateContentReadStreamAsync(cancellationToken);
        await source.CopyToAsync(stream, cancellationToken);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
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
