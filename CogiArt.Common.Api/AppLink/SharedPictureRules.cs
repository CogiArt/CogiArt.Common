// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// What may travel and be stored as a linked profile picture: a JPEG of at most <see cref="MaxBytes"/> that starts and ends as one
/// and whose frame header names a size of 1 to <see cref="MaxSidePixels"/> on each side. Nothing else, so never SVG; the image is
/// never decoded.
/// </summary>
public static class SharedPictureRules
{
    public const int MaxBytes = 256 * 1024;
    public const int MaxSidePixels = 2048;

    private const byte MarkerPrefix = 0xFF;
    private const byte StartOfImage = 0xD8;
    private const byte EndOfImage = 0xD9;
    private const byte StartOfScan = 0xDA;
    private const byte FirstFrame = 0xC0;
    private const byte LastFrame = 0xCF;
    private const byte HuffmanTables = 0xC4;
    private const byte Extension = 0xC8;
    private const byte ArithmeticTables = 0xCC;
    private const int MarkerBytes = 2;
    private const int ShortestImage = MarkerBytes + MarkerBytes;
    private const int LastByte = 1;
    private const int LengthBytes = 2;
    private const int FrameHeightOffset = 3;
    private const int FrameWidthOffset = 5;
    private const int FrameBytes = 7;

    public static bool IsAcceptable(ReadOnlySpan<byte> content)
    {
        if (content.Length is < ShortestImage or > MaxBytes
            || content[0] != MarkerPrefix || content[1] != StartOfImage
            || content[^MarkerBytes] != MarkerPrefix || content[^LastByte] != EndOfImage)
        {
            return false;
        }

        var position = MarkerBytes;
        while (position + MarkerBytes + LengthBytes <= content.Length && content[position] == MarkerPrefix)
        {
            var marker = content[position + 1];
            var segment = content[(position + MarkerBytes)..];
            var length = BinaryPrimitives.ReadUInt16BigEndian(segment);
            if (marker == StartOfScan || length < LengthBytes || length > segment.Length)
            {
                return false;
            }

            if (IsFrame(marker))
            {
                return length >= FrameBytes
                    && IsSide(BinaryPrimitives.ReadUInt16BigEndian(segment[FrameHeightOffset..]))
                    && IsSide(BinaryPrimitives.ReadUInt16BigEndian(segment[FrameWidthOffset..]));
            }

            position += MarkerBytes + length;
        }

        return false;
    }

    private static bool IsFrame(byte marker) =>
        marker is >= FirstFrame and <= LastFrame && marker is not (HuffmanTables or Extension or ArithmeticTables);

    private static bool IsSide(int pixels) => pixels is > 0 and <= MaxSidePixels;
}
