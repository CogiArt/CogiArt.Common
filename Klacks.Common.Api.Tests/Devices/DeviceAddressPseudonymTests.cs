// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Devices.Service;
using Klacks.Common.Api.Devices.Store;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Common.Api.Tests.Devices;

/// <summary>
/// The address value of the device audit: an HMAC-SHA256 of the address key under a key that is stored protected by the app's Data
/// Protection (never a plain SHA-256, which anyone can reverse for IPv4 by trying all addresses); the same after a restart; one value per
/// IPv6 /64; a key the key ring can no longer open is replaced without failing the audit; no address, no value.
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
    public async Task Without_an_address_there_is_no_value() =>
        (await Pseudonym(new EphemeralDataProtectionProvider()).OfAsync(null)).ShouldBeNull();

    private DeviceAddressPseudonym Pseudonym(IDataProtectionProvider protection) =>
        new(new DeviceAuditKeyRepository<DevicesTestDbContext>(TestDatabase.CreateDevicesContext()), protection, new DeviceAuditKeyCache(),
            TimeProvider.System, NullLogger<DeviceAddressPseudonym>.Instance);
}
