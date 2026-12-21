// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Base32 of RFC 4648 (upper-case alphabet, no padding written; padding, spaces and lower case are accepted when reading), the form
/// authenticator apps take a secret in.
/// </summary>
public static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int BitsPerChar = 5;
    private const int BitsPerByte = 8;
    private const int CharMask = 0x1F;
    private const int ByteMask = 0xFF;
    private const char Padding = '=';

    public static string Encode(ReadOnlySpan<byte> data)
    {
        var text = new StringBuilder((data.Length * BitsPerByte + BitsPerChar - 1) / BitsPerChar);
        var buffer = 0;
        var bits = 0;
        foreach (var value in data)
        {
            buffer = (buffer << BitsPerByte) | value;
            bits += BitsPerByte;
            while (bits >= BitsPerChar)
            {
                bits -= BitsPerChar;
                text.Append(Alphabet[(buffer >> bits) & CharMask]);
            }
        }

        if (bits > 0)
        {
            text.Append(Alphabet[(buffer << (BitsPerChar - bits)) & CharMask]);
        }

        return text.ToString();
    }

    /// <param name="text">The Base32 text</param>
    /// <param name="data">The bytes, or empty when the text is not Base32</param>
    public static bool TryDecode(string text, out byte[] data)
    {
        var bytes = new List<byte>(text.Length * BitsPerChar / BitsPerByte);
        var buffer = 0;
        var bits = 0;
        foreach (var character in text.Where(character => !char.IsWhiteSpace(character) && character != Padding))
        {
            var index = Alphabet.IndexOf(char.ToUpperInvariant(character), StringComparison.Ordinal);
            if (index < 0)
            {
                data = [];
                return false;
            }

            buffer = (buffer << BitsPerChar) | index;
            bits += BitsPerChar;
            if (bits >= BitsPerByte)
            {
                bits -= BitsPerByte;
                bytes.Add((byte)((buffer >> bits) & ByteMask));
            }
        }

        data = [.. bytes];
        return true;
    }
}