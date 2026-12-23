// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The smallest byte sequences that look like the pictures of a test: markers and a frame header, no image data.</summary>
internal static class TestPictures
{
    private const int HeightOffset = 13;
    private const int WidthOffset = 15;

    internal static byte[] Jpeg(int width = 256, int height = 256, int padding = 0)
    {
        byte[] head = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0, 0, 0, 0, 0x01, 0x01, 0x11, 0x00];
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(HeightOffset), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(WidthOffset), (ushort)width);
        return [.. head, .. new byte[padding], 0xFF, 0xD9];
    }
}
