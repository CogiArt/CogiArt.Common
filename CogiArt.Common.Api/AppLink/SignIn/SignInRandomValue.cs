// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The one form of the random 256-bit values of the sign-in: unpadded Base64url on the wire, the lower-case hex SHA-256 in storage.
/// Only the exact text <see cref="Base64Url"/> writes is read, so one value has one text.
/// </summary>
internal static class SignInRandomValue
{
    internal const int HashLength = SHA256.HashSizeInBytes * 2;

    internal static byte[] Create() => RandomNumberGenerator.GetBytes(SignInProtocol.ValueBytes);

    internal static byte[]? Decode(string? text)
    {
        if (text is null || text.Length != Base64Url.GetEncodedLength(SignInProtocol.ValueBytes) || !Base64Url.IsValid(text))
        {
            return null;
        }

        var value = new byte[SignInProtocol.ValueBytes];
        return Base64Url.TryDecodeFromChars(text, value, out var written)
            && written == value.Length
            && string.Equals(Base64Url.EncodeToString(value), text, StringComparison.Ordinal)
                ? value
                : null;
    }

    internal static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));

    /// <summary>Compares the hashes as bytes in fixed time.</summary>
    internal static bool Matches(byte[] value, string? storedHash)
    {
        Span<byte> stored = stackalloc byte[SHA256.HashSizeInBytes];
        return storedHash?.Length == HashLength
            && Convert.FromHexString(storedHash, stored, out _, out _) == OperationStatus.Done
            && CryptographicOperations.FixedTimeEquals(SHA256.HashData(value), stored);
    }
}
