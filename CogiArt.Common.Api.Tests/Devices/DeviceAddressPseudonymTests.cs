// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Devices.Service;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The address value of the device audit: an HMAC-SHA256 of the address key under a key that is stored protected by the app's Data
/// Protection (never a plain SHA-256, which anyone can reverse for IPv4 by trying all addresses); the same after a restart; one value per
/// IPv6 /64; a key the key ring can no longer open, or a stored value that is not even base64, is replaced without failing the audit and
/// logged as an error, once per process; no address, no value.
/// </summary>
[TestFixture]
public class DeviceAddressPseudonymTests
{
    private const string Ip = "203.0.113.7";
    private DevicesTestDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateDevicesContext();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [Test]
    public async Task The_audit_address_is_a_keyed_hash_that_survives_a_restart()
    {
        var protection = new EphemeralDataProtectionProvider();

        var first = (await Pseudonym(protection).OfAsync(Ip)).ShouldNotBeNull();

        first.Length.ShouldBe(64);
        first.ShouldNotBe(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(AuthThrottleCounters.AddressKey(Ip, string.Empty)))));
        (await Pseudonym(protection).OfAsync(Ip)).ShouldBe(first);
        (await Pseudonym(protection).OfAsync("203.0.113.8")).ShouldNotBe(first);
        (await Pseudonym(protection).OfAsync("2001:db8:1:2::1")).ShouldBe(await Pseudonym(protection).OfAsync("2001:db8:1:2::ffff"));
        var stored = await _context.Set<DeviceAuditKey>().AsNoTracking().SingleAsync();
        protection.CreateProtector(DeviceAddressPseudonym.KeyPurpose).Unprotect(Convert.FromBase64String(stored.ProtectedKey)).Length.ShouldBe(32);
    }

    [Test]
    public async Task A_key_the_key_ring_cannot_open_is_replaced_and_the_audit_goes_on()
    {
        var before = (await Pseudonym(new EphemeralDataProtectionProvider()).OfAsync(Ip)).ShouldNotBeNull();
        var newRing = new EphemeralDataProtectionProvider();

        var after = (await Pseudonym(newRing).OfAsync(Ip)).ShouldNotBeNull();

        after.ShouldNotBe(before);
        (await Pseudonym(newRing).OfAsync(Ip)).ShouldBe(after);
    }

    [Test]
    public async Task A_replaced_key_is_logged_as_an_error()
    {
        await Pseudonym(new EphemeralDataProtectionProvider()).OfAsync(Ip);
        var capture = new LogCapture();

        (await Pseudonym(new EphemeralDataProtectionProvider(), capture: capture).OfAsync(Ip)).ShouldNotBeNull();

        capture.ErrorCount.ShouldBe(1);
        capture.Messages.Single().ShouldBe(DeviceAddressPseudonym.ReplacedMessage);
    }

    [Test]
    public async Task A_stored_key_that_is_not_base64_is_replaced_once_and_the_audit_goes_on()
    {
        _context.Add(new DeviceAuditKey { ProtectedKey = "not base64 !", CreatedUtc = DateTime.UtcNow });
        await _context.SaveChangesAsync();
        var protection = new EphemeralDataProtectionProvider();
        var cache = new DeviceAuditKeyCache();
        var capture = new LogCapture();

        var first = (await Pseudonym(protection, cache, capture).OfAsync(Ip)).ShouldNotBeNull();

        (await Pseudonym(protection, cache, capture).OfAsync(Ip)).ShouldBe(first);
        capture.ErrorCount.ShouldBe(1);
        var stored = await TestDatabase.CreateDevicesContext().Set<DeviceAuditKey>().AsNoTracking().SingleAsync();
        protection.CreateProtector(DeviceAddressPseudonym.KeyPurpose).Unprotect(Convert.FromBase64String(stored.ProtectedKey)).Length.ShouldBe(32);
    }

    [Test]
    public async Task Without_an_address_there_is_no_value() =>
        (await Pseudonym(new EphemeralDataProtectionProvider()).OfAsync(null)).ShouldBeNull();

    private static DeviceAddressPseudonym Pseudonym(IDataProtectionProvider protection, DeviceAuditKeyCache? cache = null, LogCapture? capture = null) =>
        new(new DeviceAuditKeyRepository<DevicesTestDbContext>(TestDatabase.CreateDevicesContext()), protection, cache ?? new DeviceAuditKeyCache(),
            TimeProvider.System,
            capture is null ? NullLogger<DeviceAddressPseudonym>.Instance : new CapturingLogger<DeviceAddressPseudonym>(capture));
}
