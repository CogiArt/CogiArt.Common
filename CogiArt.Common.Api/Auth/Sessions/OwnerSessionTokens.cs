// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Makes and hashes owner session ids: <see cref="OwnerSessionDefaults.TokenRandomBytes"/> random bytes in Base64url without padding;
/// only the lower-case hex SHA-256 of the id string is ever stored or looked up.
/// </summary>
public static class OwnerSessionTokens
{
    public static OwnerSessionToken New()
    {
        var plain = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(OwnerSessionDefaults.TokenRandomBytes));
        return new OwnerSessionToken(plain, Hash(plain));
    }

    /// <param name="plainToken">The session id from the cookie</param>
    public static string Hash(string plainToken) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(plainToken)));
}