// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>A JSON body whose second half is sent only after something else happened.</summary>
/// <param name="body">The value sent</param>
/// <param name="between">Runs after the first half is on its way</param>
internal sealed class LateBodyContent : HttpContent
{
    private readonly byte[] _body;
    private readonly Func<Task> _between;

    internal LateBodyContent(object body, Func<Task> between)
    {
        _body = JsonSerializer.SerializeToUtf8Bytes(body);
        _between = between;
        Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);
    }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        var half = _body.Length / 2;
        await stream.WriteAsync(_body.AsMemory(0, half));
        await stream.FlushAsync();
        await _between();
        await stream.WriteAsync(_body.AsMemory(half));
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _body.Length;
        return true;
    }
}
