// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The address value of the device audit: the lower-hex HMAC-SHA256 of the address key (IPv4 address, IPv6 /64) under a random key that
/// is stored in <c>device_audit_key</c> protected by the app's Data Protection (purpose <see cref="KeyPurpose"/>; the library never sets
/// Data Protection up itself). Without the key ring the stored value cannot be turned back into an address by trying all of them, as a
/// plain SHA-256 could. The key is made on first use and kept for the process; a key the key ring can no longer open is replaced (older
/// values are then no longer comparable; logged as an error), as is a stored value that is not even base64. Never fails the caller: any failure is logged and gives no value.
/// </summary>
/// <param name="keys">The stored key</param>
/// <param name="protection">The app's Data Protection</param>
/// <param name="cache">The opened key for the process</param>
/// <param name="time">The clock of a new key</param>
/// <param name="logger">Logs a replaced or unavailable key</param>
public sealed class DeviceAddressPseudonym(
    IDeviceAuditKeyRepository keys, IDataProtectionProvider protection, DeviceAuditKeyCache cache, TimeProvider time, ILogger<DeviceAddressPseudonym> logger)
{
    public const string KeyPurpose = "CogiArt.Common.Devices.AuditAddress.v1";
    private const int KeyBytes = 32;
    public const string ReplacedMessage = "The device audit key could not be opened with the key ring (or was not valid base64) and was replaced; older audit addresses no longer compare.";
    private const string UnavailableMessage = "The device audit key is not available; the audit row is written without an address ({ErrorType}).";

    /// <param name="ip">A client address, or null</param>
    /// <returns>The audit value of the address, or null without an address or key</returns>
    public async Task<string?> OfAsync(string? ip)
    {
        if (ip is null)
        {
            return null;
        }

        try
        {
            var key = await KeyAsync();
            return Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(AuthThrottleCounters.AddressKey(ip, string.Empty))));
        }
        catch (Exception exception)
        {
            logger.LogWarning(UnavailableMessage, exception.GetType().Name);
            return null;
        }
    }

    public override string ToString() => nameof(DeviceAddressPseudonym);

    private async Task<byte[]> KeyAsync()
    {
        if (cache.Key is { } known)
        {
            return known;
        }

        await cache.Gate.WaitAsync();
        try
        {
            cache.Key ??= await LoadAsync();
            return cache.Key;
        }
        finally
        {
            cache.Gate.Release();
        }
    }

    private async Task<byte[]> LoadAsync()
    {
        var protector = protection.CreateProtector(KeyPurpose);
        var stored = await keys.FindAsync();
        if (stored is null)
        {
            var fresh = RandomNumberGenerator.GetBytes(KeyBytes);
            stored = await keys.AddOrGetAsync(NewRow(protector, fresh));
        }

        try
        {
            return protector.Unprotect(Convert.FromBase64String(stored));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            var replacement = RandomNumberGenerator.GetBytes(KeyBytes);
            await keys.ReplaceAsync(NewRow(protector, replacement));
            logger.LogError(ReplacedMessage);
            return replacement;
        }
    }

    private DeviceAuditKey NewRow(IDataProtector protector, byte[] key) =>
        new() { ProtectedKey = Convert.ToBase64String(protector.Protect(key)), CreatedUtc = time.GetUtcNow().UtcDateTime };
}
