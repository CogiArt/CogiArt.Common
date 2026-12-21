// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Core.Audit;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The audit keyring over the McpClient key row: the key is made once and stored only protected, the same data gives the same HMAC
/// across processes with the same key ring, another key ring cannot open it and replaces it (the values then differ), and a plain
/// SHA-256 of the data is never the stored value.
/// </summary>
[TestFixture]
public class KcAuditKeyringTests
{
    private const string Purpose = "CogiArt.Common.McpClient.AuditHmac.v1";
    private static readonly byte[] Data = Encoding.UTF8.GetBytes("{\"q\":\"x\"}");

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_key_is_made_once_stored_protected_and_gives_stable_values()
    {
        var protection = new EphemeralDataProtectionProvider();
        await using var context = TestDatabase.CreateMcpClientContext();

        var first = await Keyring(context, protection).HmacAsync(Data);
        var second = await Keyring(context, protection).HmacAsync(Data);

        first.ShouldBe(second);
        first.Length.ShouldBe(64);
        first.ShouldNotBe(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Data)));
        var stored = await context.Set<McpClientAuditKey>().AsNoTracking().SingleAsync();
        stored.ProtectedKey.ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_key_the_key_ring_cannot_open_is_replaced()
    {
        await using var context = TestDatabase.CreateMcpClientContext();
        var before = await Keyring(context, new EphemeralDataProtectionProvider()).HmacAsync(Data);
        var other = Keyring(context, new EphemeralDataProtectionProvider());

        (await other.EnsureKeyAsync()).ShouldBeTrue();
        (await other.HmacAsync(Data)).ShouldNotBe(before);
    }

    private static KcAuditKeyring Keyring(McpClientTestDbContext context, IDataProtectionProvider protection) =>
        new(new McpClientAuditKeyStore<McpClientTestDbContext>(context), protection.CreateProtector(Purpose), new KcAuditKeyCache(), TimeProvider.System);
}
