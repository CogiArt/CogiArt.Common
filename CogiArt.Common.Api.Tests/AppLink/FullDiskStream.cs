// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A file that exists but takes no content, like one on a full disk.</summary>
internal sealed class FullDiskStream(Stream file) : MemoryStream
{
    public override void Write(byte[] buffer, int offset, int count) => throw new IOException("disk full");

    public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("disk full");

    protected override void Dispose(bool disposing)
    {
        file.Dispose();
        base.Dispose(disposing);
    }
}
