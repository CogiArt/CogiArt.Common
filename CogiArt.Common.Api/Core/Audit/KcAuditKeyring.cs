// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace CogiArt.Common.Api.Core.Audit;

/// <summary>
/// The keyed HMAC of an area's audit values: a random 32-byte key, stored by the area protected by the app's Data Protection under the
/// area's own purpose (the library never sets Data Protection up), made on first use, kept for the process, and replaced when the key
/// ring can no longer open it (older values then no longer compare). A keyed HMAC instead of a plain hash, because audited values are
/// often short and guessable. Same scheme as the Devices audit addresses.
/// </summary>
/// <param name="store">The area's key row</param>
/// <param name="protector">The area's protector (its own purpose)</param>
/// <param name="cache">The area's opened key for the process</param>
/// <param name="time">The clock of a new key</param>
public sealed class KcAuditKeyring(IKcAuditKeyStore store, IDataProtector protector, KcAuditKeyCache cache, TimeProvider time)
{
    private const int KeyBytes = 32;

    /// <param name="data">The bytes to sign</param>
    /// <returns>The lower-hex HMAC-SHA256 of <paramref name="data"/> under the area's key</returns>
    public async Task<string> HmacAsync(ReadOnlyMemory<byte> data)
    {
        var key = await KeyAsync();
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, data.Span));
    }

    /// <returns>True when the stored key could not be opened and was replaced by this call</returns>
    public async Task<bool> EnsureKeyAsync()
    {
        if (cache.Key is not null)
        {
            return false;
        }

        await cache.Gate.WaitAsync();
        try
        {
            if (cache.Key is not null)
            {
                return false;
            }

            var (key, replaced) = await LoadAsync();
            cache.Key = key;
            return replaced;
        }
        finally
        {
            cache.Gate.Release();
        }
    }

    public override string ToString() => nameof(KcAuditKeyring);

    private async Task<byte[]> KeyAsync()
    {
        await EnsureKeyAsync();
        return cache.Key!;
    }

    private async Task<(byte[] Key, bool Replaced)> LoadAsync()
    {
        var now = time.GetUtcNow().UtcDateTime;
        var stored = await store.FindAsync()
            ?? await store.AddOrGetAsync(Convert.ToBase64String(protector.Protect(RandomNumberGenerator.GetBytes(KeyBytes))), now);
        try
        {
            return (protector.Unprotect(Convert.FromBase64String(stored)), false);
        }
        catch (CryptographicException)
        {
            var replacement = RandomNumberGenerator.GetBytes(KeyBytes);
            await store.ReplaceAsync(Convert.ToBase64String(protector.Protect(replacement)), now);
            return (replacement, true);
        }
    }
}
