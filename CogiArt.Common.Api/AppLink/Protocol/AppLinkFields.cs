// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// Joins fields for a MAC, a key derivation or associated data: each field is preceded by its length (4 bytes, big endian), so two
/// different field lists never give the same bytes.
/// </summary>
internal static class AppLinkFields
{
    private const int LengthBytes = sizeof(int);

    internal static byte[] Join(params byte[][] fields)
    {
        var joined = new byte[fields.Sum(field => LengthBytes + field.Length)];
        var offset = 0;
        foreach (var field in fields)
        {
            BinaryPrimitives.WriteInt32BigEndian(joined.AsSpan(offset), field.Length);
            field.CopyTo(joined, offset + LengthBytes);
            offset += LengthBytes + field.Length;
        }

        return joined;
    }

    internal static byte[] Text(string value) => Encoding.UTF8.GetBytes(value);
}
