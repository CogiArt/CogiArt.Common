// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Service;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// Devices follow the owner's sign-in: a password change, a confirmed authenticator and a removed authenticator revoke every device
/// (one audit row each, no address) and end every waiting pairing code at the same moment, even one made by the changing session (one
/// burnt row each); an owner reset deletes the devices, keeps the audit, and a code made before the reset no longer
/// pairs. Signing out the other sessions keeps the devices; a device ends a year after pairing by default. Without the Devices tables the same Auth steps work unchanged. The real container
/// hands the one code store to the three Auth repositories when Devices are on, and builds them without it when Devices are off; its
/// start warns once when the app's key ring is not persisted (audit addresses would not compare after a restart).
/// </summary>
[TestFixture]
public class DevicesLifecycleTests
{
    private const string Ip = "203.0.113.7";
    private const string Server = "https://example.org";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionId = Guid.NewGuid();
    private DevicesTestDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateDevicesContext();
        var now = Start.UtcDateTime;
        _context.Add(new OwnerAccount { Id = 1, PasswordHash = "hash", CreatedUtc = now, PasswordChangedUtc = now });
        _context.Add(new OwnerSession
        {
            Id = SessionId, OwnerId = 1, TokenHash = new string('a', 64), CreatedUtc = now, LastSeenUtc = now, AuthenticatedUtc = now,
            IdleExpiresUtc = now.AddDays(2), AbsoluteExpiresUtc = now.AddDays(7),
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [Test]
    public async Task A_password_change_revokes_every_device_with_an_audit_row_each()
    {
        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        var changed = Start.UtcDateTime.AddMinutes(1);

        (await new OwnerAccountRepository<DevicesTestDbContext>(_context).SavePasswordAsync(await CredentialVersionAsync(), "new hash", changed, SessionId)).ShouldBeTrue();

        (await _context.Set<PairedDevice>().AsNoTracking().Select(device => device.RevokedUtc).ToListAsync()).ShouldAllBe(revoked => revoked == changed);
        var audit = await _context.Set<DeviceEvent>().AsNoTracking().ToListAsync();
        audit.Count.ShouldBe(2);
        audit.ShouldAllBe(row => row.Kind == DeviceEventKind.RevokedWithSessions && row.DeviceId != null && row.IpHash == null);
    }

    [Test]
    public async Task A_password_change_whose_checked_number_was_raised_meanwhile_changes_nothing()
    {
        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);
        var checkedVersion = await CredentialVersionAsync();
        await _context.Set<OwnerAccount>().ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.CredentialVersion, checkedVersion + 1));

        (await new OwnerAccountRepository<DevicesTestDbContext>(_context)
            .SavePasswordAsync(checkedVersion, "new hash", Start.UtcDateTime, SessionId)).ShouldBeFalse();

        (await PasswordHashAsync()).ShouldBe("hash");
        (await ActiveCountAsync()).ShouldBe(1);
    }

    private async Task<long> CredentialVersionAsync() =>
        (await _context.Set<OwnerAccount>().AsNoTracking().SingleAsync()).CredentialVersion;

    private async Task<string> PasswordHashAsync() =>
        (await _context.Set<OwnerAccount>().AsNoTracking().SingleAsync()).PasswordHash;

    [Test]
    public async Task Confirming_and_removing_the_authenticator_revoke_every_device()
    {
        var repository = new OwnerSecondFactorRepository<DevicesTestDbContext>(_context);
        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        (await repository.EnableTotpAsync(await CredentialVersionAsync(), "protected", 1, Start.UtcDateTime.AddMinutes(1), [], SessionId)).ShouldBeTrue();
        (await ActiveCountAsync()).ShouldBe(0);

        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime.AddMinutes(2));
        (await repository.DisableTotpAsync(await CredentialVersionAsync(), Start.UtcDateTime.AddMinutes(3), SessionId)).ShouldBeTrue();
        (await ActiveCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_code_made_before_a_password_change_no_longer_pairs_even_from_the_changing_session()
    {
        var (owner, pairing, codes) = Services();
        var code = (await owner.CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Created!.Code;

        (await new OwnerAccountRepository<DevicesTestDbContext>(_context, codes).SavePasswordAsync(await CredentialVersionAsync(), "new hash", Start.UtcDateTime, SessionId)).ShouldBeTrue();

        (await pairing.PairAsync(new DevicePairRequest(code, "Laptop", null, null), new DeviceClient(Ip, null, Server)))
            .Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(0);
        (await _context.Set<DeviceEvent>().AsNoTracking().SingleAsync(row => row.Kind != DeviceEventKind.CodeCreated)).Kind.ShouldBe(DeviceEventKind.CodeBurnt);
    }

    [Test]
    public async Task Setting_up_and_removing_the_authenticator_end_waiting_codes()
    {
        var (owner, pairing, codes) = Services();
        var repository = new OwnerSecondFactorRepository<DevicesTestDbContext>(_context, codes);
        var first = (await owner.CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Created!.Code;

        (await repository.EnableTotpAsync(await CredentialVersionAsync(), "protected", 1, Start.UtcDateTime.AddMinutes(1), [], SessionId)).ShouldBeTrue();
        var second = (await owner.CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Created!.Code;
        (await repository.DisableTotpAsync(await CredentialVersionAsync(), Start.UtcDateTime.AddMinutes(2), SessionId)).ShouldBeTrue();

        (await pairing.PairAsync(new DevicePairRequest(first, "Laptop", null, null), new DeviceClient(Ip, null, Server)))
            .Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        (await pairing.PairAsync(new DevicePairRequest(second, "Laptop", null, null), new DeviceClient("203.0.113.8", null, Server)))
            .Outcome.ShouldNotBe(DevicePairOutcome.Paired);
        (await _context.Set<DeviceEvent>().CountAsync(row => row.Kind == DeviceEventKind.CodeBurnt)).ShouldBe(2);
    }

    [Test]
    public async Task With_devices_on_the_container_hands_the_one_code_store_to_the_auth_repositories()
    {
        await using var provider = Container(devices: true);
        var store = provider.GetRequiredService<PendingPairingCodeStore>();
        provider.GetRequiredService<IPairingCodeRevoker>().ShouldBeSameAs(store);
        var now = Start.UtcDateTime;
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;

        store.Create(1, SessionId, null, KcDevicesOptionsTests.ValidScope, now, TimeSpan.FromMinutes(10));
        (await services.GetRequiredService<IOwnerAccountRepository>().SavePasswordAsync(await CredentialVersionAsync(), "new hash", now, SessionId)).ShouldBeTrue();
        store.Status(1, now).State.ShouldBe(PairingCodeState.None);

        store.Create(1, SessionId, null, KcDevicesOptionsTests.ValidScope, now, TimeSpan.FromMinutes(10));
        (await services.GetRequiredService<IOwnerSecondFactorRepository>().EnableTotpAsync(await CredentialVersionAsync(), "protected", 1, now.AddMinutes(1), [], SessionId)).ShouldBeTrue();
        store.Status(1, now).State.ShouldBe(PairingCodeState.None);

        store.Create(1, SessionId, null, KcDevicesOptionsTests.ValidScope, now, TimeSpan.FromMinutes(10));
        (await services.GetRequiredService<IOwnerReset>().ResetAsync(now.AddMinutes(2))).ShouldBeTrue();
        store.Status(1, now).State.ShouldBe(PairingCodeState.None);
    }

    [Test]
    public async Task With_devices_off_the_container_builds_the_auth_repositories_without_a_code_store()
    {
        await using var provider = Container(devices: false);
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;

        provider.GetService<IPairingCodeRevoker>().ShouldBeNull();
        services.GetRequiredService<IOwnerAccountRepository>().ShouldNotBeNull();
        services.GetRequiredService<IOwnerSecondFactorRepository>().ShouldNotBeNull();
        (await services.GetRequiredService<IOwnerReset>().ResetAsync(Start.UtcDateTime)).ShouldBeTrue();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_start_warns_when_the_key_ring_is_not_persisted(bool persisted)
    {
        var capture = new LogCapture();
        var folder = Directory.CreateTempSubdirectory("kc-keyring-");
        try
        {
            await using var provider = Container(devices: true, capture, persisted ? folder : null);

            await ActivatorUtilities.CreateInstance<DevicesKeyRingStartWarning>(provider).StartAsync(CancellationToken.None);

            capture.Messages.Count(message => message == DevicesKeyRingStartWarning.NotPersistedMessage).ShouldBe(persisted ? 0 : 1);
            capture.Messages.Count(message => message == DevicesKeyRingStartWarning.UnprotectedAtRestMessage).ShouldBe(persisted ? 1 : 0);
            new ServiceCollection()
                .AddCogiArtCommon<DevicesTestDbContext>(options =>
                {
                    options.Speech.Enabled = false;
                options.Auth.Enabled = true;
                    KcAuthOptionsTests.Valid(options.Auth);
                    options.Devices.Enabled = true;
                    KcDevicesOptionsTests.Valid(options.Devices);
                })
                .Count(descriptor => descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(DevicesKeyRingStartWarning))
                .ShouldBe(1);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Test]
    public async Task Signing_out_the_other_sessions_keeps_the_devices()
    {
        await DevicesTestHost.AddDeviceAsync(Start.UtcDateTime);

        await new OwnerSessionRepository<DevicesTestDbContext>(_context).RevokeOthersAsync(SessionId, Start.UtcDateTime.AddMinutes(1));

        (await ActiveCountAsync()).ShouldBe(1);
    }

    [Test]
    public void A_device_paired_a_year_ago_has_expired_even_when_used_daily()
    {
        var options = new KcDevicesOptions();
        var paired = Start.UtcDateTime;
        var device = new PairedDevice { CreatedUtc = paired, LastUsedUtc = paired.AddDays(365) };

        device.StateAt(DeviceExpiry.At(paired.AddDays(365), options)).ShouldBe(DeviceState.Expired);
        device.StateAt(DeviceExpiry.At(paired.AddDays(364), options)).ShouldBe(DeviceState.Active);
    }

    [Test]
    public async Task A_reset_deletes_the_devices_keeps_the_audit_and_ends_waiting_codes()
    {
        var options = new CogiArtCommonOptions();
        options.Devices.Enabled = true;
        KcDevicesOptionsTests.Valid(options.Devices);
        var time = new ManualTimeProvider(Start);
        var codes = new PendingPairingCodeStore(Options.Create(options));
        var repository = new PairedDeviceRepository<DevicesTestDbContext>(_context);
        var pseudonym = Pseudonym();
        var owner = new DeviceService(repository, codes, new SingleOwnerId(), pseudonym, Options.Create(options), time);
        var pairing = new DevicePairingService(repository, codes, new AuthThrottleRepository<DevicesTestDbContext>(_context), pseudonym, Options.Create(options),
            time, NullLogger<DevicePairingService>.Instance);
        var first = (await owner.CreateCodeAsync(SessionId, null, null, "https://example.org", null, CancellationToken.None)).Created!.Code;
        (await pairing.PairAsync(new DevicePairRequest(first, "Laptop", null, null), new DeviceClient("203.0.113.7", null, "https://example.org")))
            .Outcome.ShouldBe(DevicePairOutcome.Paired);
        var waiting = (await owner.CreateCodeAsync(SessionId, null, null, "https://example.org", null, CancellationToken.None)).Created!.Code;

        await new OwnerReset<DevicesTestDbContext>(_context).ResetAsync(Start.UtcDateTime);

        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(0);
        (await _context.Set<DeviceEvent>().CountAsync(row => row.Kind == DeviceEventKind.Paired)).ShouldBe(1);
        (await pairing.PairAsync(new DevicePairRequest(waiting, "Laptop", null, null), new DeviceClient("203.0.113.7", null, "https://example.org")))
            .Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
    }

    [Test]
    public async Task A_pairing_during_a_reset_that_is_not_yet_committed_waits_and_leaves_no_device()
    {
        await using var blocker = TestDatabase.CreateDevicesContext();
        await using var blocking = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE sign_in_event IN SHARE ROW EXCLUSIVE MODE");
        await using var resetContext = TestDatabase.CreateDevicesContext();
        var resetting = new OwnerReset<DevicesTestDbContext>(resetContext).ResetAsync(Start.UtcDateTime);
        await WaitForWaitersAsync(1, resetting);
        resetting.IsCompleted.ShouldBeFalse();

        await using var pairContext = TestDatabase.CreateDevicesContext();
        var pairing = AddDeviceOfTheSessionAsync(pairContext);
        await WaitForWaitersAsync(2, pairing);
        var pairedBeforeCommit = pairing.IsCompleted;
        await blocking.CommitAsync();
        (await resetting).ShouldBeTrue();

        (await pairing).ShouldBe(DeviceAddOutcome.SessionEnded);
        pairedBeforeCommit.ShouldBeFalse();
        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_reset_waits_for_a_pairing_under_way_and_deletes_its_device()
    {
        await using var blocker = TestDatabase.CreateDevicesContext();
        await using var blocking = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE device_event IN SHARE ROW EXCLUSIVE MODE");
        await using var pairContext = TestDatabase.CreateDevicesContext();
        var pairing = AddDeviceOfTheSessionAsync(pairContext);
        await WaitForWaitersAsync(1, pairing);

        await using var resetContext = TestDatabase.CreateDevicesContext();
        var resetting = new OwnerReset<DevicesTestDbContext>(resetContext).ResetAsync(Start.UtcDateTime);
        await WaitForWaitersAsync(2, resetting);
        resetting.IsCompleted.ShouldBeFalse();
        await blocking.CommitAsync();

        (await pairing).ShouldBe(DeviceAddOutcome.Added);
        (await resetting).ShouldBeTrue();
        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(0);
    }

    private static Task<DeviceAddOutcome> AddDeviceOfTheSessionAsync(DevicesTestDbContext context)
    {
        var options = new KcDevicesOptions();
        KcDevicesOptionsTests.Valid(options);
        var now = Start.UtcDateTime;
        var device = new PairedDevice
        {
            Id = Guid.NewGuid(), OwnerId = 1, Name = "Laptop", TokenHash = new string('b', 64), DisplaySuffix = "abcd",
            Scope = KcDevicesOptionsTests.ValidScope, CreatedUtc = now,
        };
        return new PairedDeviceRepository<DevicesTestDbContext>(context).AddAsync(
            device, SessionId, options.MaxActiveDevices, DeviceExpiry.At(now, options),
            new DeviceEvent { Id = Guid.NewGuid(), OccurredUtc = now, Kind = DeviceEventKind.Paired });
    }

    /// <summary>Returns when so many wait for a lock, or when <paramref name="running"/> ended without waiting.</summary>
    private static async Task WaitForWaitersAsync(int count, Task running)
    {
        await using var context = TestDatabase.CreateDevicesContext();
        var watch = Stopwatch.StartNew();
        while (!running.IsCompleted
               && await context.Database.SqlQueryRaw<int>(
                       "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync() < count)
        {
            watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20), "Nothing waits for the lock.");
            await Task.Delay(20);
        }
    }

    [Test]
    public async Task Without_the_devices_tables_the_auth_steps_work_unchanged()
    {
        await using var context = new AuthOnlyTestDbContext(
            new DbContextOptionsBuilder<AuthOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        (await new OwnerAccountRepository<AuthOnlyTestDbContext>(context).SavePasswordAsync(await CredentialVersionAsync(), "new hash", Start.UtcDateTime, SessionId)).ShouldBeTrue();
        (await new OwnerSecondFactorRepository<AuthOnlyTestDbContext>(context).EnableTotpAsync(await CredentialVersionAsync(), "p", 1, Start.UtcDateTime, [], SessionId)).ShouldBeTrue();
        await new OwnerReset<AuthOnlyTestDbContext>(context).ResetAsync(Start.UtcDateTime);
    }

    private (DeviceService Owner, DevicePairingService Pairing, PendingPairingCodeStore Codes) Services()
    {
        var options = new CogiArtCommonOptions();
        options.Devices.Enabled = true;
        KcDevicesOptionsTests.Valid(options.Devices);
        var time = new ManualTimeProvider(Start);
        var codes = new PendingPairingCodeStore(Options.Create(options));
        var repository = new PairedDeviceRepository<DevicesTestDbContext>(_context);
        return (
            new DeviceService(repository, codes, new SingleOwnerId(), Pseudonym(), Options.Create(options), time),
            new DevicePairingService(repository, codes, new AuthThrottleRepository<DevicesTestDbContext>(_context), Pseudonym(), Options.Create(options),
                time, NullLogger<DevicePairingService>.Instance),
            codes);
    }

    [Test]
    public async Task The_start_does_not_warn_when_the_framework_default_persists_the_key_ring()
    {
        Assume.That(FileSystemXmlRepository.DefaultKeyStorageDirectory, Is.Not.Null, "needs a user profile with the default key folder");
        var capture = new LogCapture();
        await using var provider = Container(devices: true, capture, frameworkDefault: true);

        await ActivatorUtilities.CreateInstance<DevicesKeyRingStartWarning>(provider).StartAsync(CancellationToken.None);

        capture.Messages.ShouldNotContain(DevicesKeyRingStartWarning.NotPersistedMessage);
        capture.Messages.Count(message => message == DevicesKeyRingStartWarning.UnprotectedAtRestMessage).ShouldBe(OperatingSystem.IsWindows() ? 0 : 1);
    }

    private static ServiceProvider Container(bool devices, LogCapture? capture = null, DirectoryInfo? keyRing = null, bool frameworkDefault = false)
    {
        var services = new ServiceCollection()
            .AddLogging(logging =>
            {
                if (capture is not null)
                {
                    logging.AddProvider(new CapturingLoggerProvider(capture));
                }
            })
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddScoped(_ => TestDatabase.CreateDevicesContext());
        if (frameworkDefault)
        {
            services.AddDataProtection();
        }
        else if (keyRing is null)
        {
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        }
        else
        {
            services.AddDataProtection().PersistKeysToFileSystem(keyRing);
        }

        return services
            .AddCogiArtCommon<DevicesTestDbContext>(options =>
            {
                options.Speech.Enabled = false;
                options.Auth.Enabled = true;
                KcAuthOptionsTests.Valid(options.Auth);
                options.Devices.Enabled = devices;
                if (devices)
                {
                    KcDevicesOptionsTests.Valid(options.Devices);
                }
            })
            .BuildServiceProvider();
    }

    private DeviceAddressPseudonym Pseudonym() =>
        new(new DeviceAuditKeyRepository<DevicesTestDbContext>(_context), new EphemeralDataProtectionProvider(), new DeviceAuditKeyCache(), TimeProvider.System,
            NullLogger<DeviceAddressPseudonym>.Instance);

    private Task<int> ActiveCountAsync() => _context.Set<PairedDevice>().CountAsync(device => device.RevokedUtc == null);
}
