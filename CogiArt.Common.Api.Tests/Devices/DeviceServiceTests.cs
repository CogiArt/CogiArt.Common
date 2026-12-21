// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Devices;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Service;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The Devices services over the test database: a code from a signed-in session pairs one device (only its token hash stored, the audit
/// row with the address pseudonym), dies with its session, respects the device limit and never sticks when the pairing step fails; wrong
/// tries burn the code (audited) and the address brake stops one address; the origin rule; rename and revoke with their audit rows; the
/// list with states, last use and address; the last-use write at most once per interval; the sweep.
/// </summary>
[TestFixture]
public class DeviceServiceTests
{
    private const string Ip = "203.0.113.7";
    private const string Server = "https://example.org";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionId = Guid.NewGuid();
    private ManualTimeProvider _time = null!;
    private DevicesTestDbContext _context = null!;
    private CogiArtCommonOptions _options = null!;
    private PendingPairingCodeStore _codes = null!;
    private readonly EphemeralDataProtectionProvider _protection = new();
    private DeviceAuditKeyCache _auditKey = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _context = TestDatabase.CreateDevicesContext();
        _options = new CogiArtCommonOptions();
        _options.Devices.Enabled = true;
        KcDevicesOptionsTests.Valid(_options.Devices);
        _options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope, "read"];
        _codes = new PendingPairingCodeStore(Options.Create(_options));
        _auditKey = new DeviceAuditKeyCache();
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
    public async Task A_code_pairs_one_device_whose_token_hash_only_is_stored()
    {
        var code = await CodeAsync(label: "Office", scope: "read");

        var result = await Pair(code, name: "Laptop", os: "win", arch: "sparc");

        result.Outcome.ShouldBe(DevicePairOutcome.Paired);
        var paired = result.Paired.ShouldNotBeNull();
        paired.Token.ShouldStartWith(KcDevicesOptionsTests.ValidPrefix);
        paired.Scope.ShouldBe("read");
        paired.ServerOrigin.ShouldBe(Server);
        paired.ToString().ShouldNotContain(paired.Token);
        var row = await _context.Set<PairedDevice>().AsNoTracking().SingleAsync();
        row.Id.ShouldBe(paired.DeviceId);
        row.TokenHash.ShouldBe(KcTokenGenerator.Hash(paired.Token));
        (row.Name, row.Label, row.Os, row.Arch, row.LastSeenIp, row.Origin).ShouldBe(("Laptop", "Office", "win", null, Ip, null));
        var audit = await _context.Set<DeviceEvent>().AsNoTracking().SingleAsync(row => row.Kind == DeviceEventKind.Paired);
        (audit.DeviceId, audit.DeviceName).ShouldBe((paired.DeviceId, "Laptop"));
        audit.IpHash.ShouldBe(await Pseudonym().OfAsync(Ip));
        audit.IpHash.ShouldNotContain(Ip);
        Owner().CodeStatus().ShouldBe(new PairingCodeStatus(PairingCodeState.Paired, Start.UtcDateTime.AddMinutes(10), paired.DeviceId));
        (await Pair(code)).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
    }

    [Test]
    public async Task Creating_and_cancelling_a_code_is_audited_without_the_code()
    {
        var code = await CodeAsync();
        await Owner().CancelCodeAsync(Ip);
        await Owner().CancelCodeAsync(Ip);

        var rows = await _context.Set<DeviceEvent>().AsNoTracking().OrderBy(row => row.Kind).ToListAsync();
        rows.Select(row => row.Kind).ShouldBe([DeviceEventKind.CodeCreated, DeviceEventKind.CodeCancelled]);
        rows.ShouldAllBe(row => row.IpHash != null && row.DeviceId == null);
        rows.ShouldAllBe(row => !(row.DeviceName ?? string.Empty).Contains(code));
    }

    [Test]
    public async Task The_events_say_same_or_other_address_than_the_device_and_never_the_value()
    {
        var code = await CodeAsync();
        _time.Advance(TimeSpan.FromMinutes(1));
        var paired = (await Pair(code, ip: "198.51.100.4")).Paired.ShouldNotBeNull();
        _time.Advance(TimeSpan.FromMinutes(1));
        (await Owner().RenameAsync(paired.DeviceId, "Desk", "198.51.100.99")).ShouldBe(DeviceRenameOutcome.Renamed);

        var events = await Owner().ListEventsAsync(1, 50, CancellationToken.None);

        events.Select(row => row.Kind).ShouldBe([DeviceEventKind.Renamed, DeviceEventKind.Paired, DeviceEventKind.CodeCreated]);
        events.Select(row => row.Address).ShouldBe([DeviceEventAddress.Other, DeviceEventAddress.Same, null]);
        typeof(DeviceEventSummary).GetProperties().Select(property => property.Name).ShouldNotContain("IpHash");
    }

    [Test]
    public async Task The_link_carries_server_and_code_only_with_a_link_scheme()
    {
        (await Owner().CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Created.ShouldNotBeNull().Link.ShouldBeNull();
        _options.Devices.LinkScheme = "kc-test";

        var created = (await Owner().CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Created.ShouldNotBeNull();

        created.Link.ShouldBe("kc-test://pair?server=https%3A%2F%2Fexample.org&code=" + created.Code);
    }

    [TestCase("", null, DeviceCodeOutcome.Created)]
    [TestCase("bad\u202Elabel", null, DeviceCodeOutcome.InvalidLabel)]
    [TestCase("this label is far longer than forty characters allowed", null, DeviceCodeOutcome.InvalidLabel)]
    [TestCase(null, "other", DeviceCodeOutcome.InvalidScope)]
    public async Task A_code_request_checks_label_and_scope(string? label, string? scope, DeviceCodeOutcome expected) =>
        (await Owner().CreateCodeAsync(SessionId, label, scope, Server, Ip, CancellationToken.None)).Outcome.ShouldBe(expected);

    [Test]
    public async Task A_code_dies_with_its_session()
    {
        var code = await CodeAsync();
        await _context.Set<OwnerSession>().ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, Start.UtcDateTime));

        (await Pair(code)).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        Owner().CodeStatus().State.ShouldBe(PairingCodeState.None);
        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_device_limit_refuses_a_new_code()
    {
        _options.Devices.MaxActiveDevices = 1;
        (await Pair(await CodeAsync())).Outcome.ShouldBe(DevicePairOutcome.Paired);

        (await Owner().CreateCodeAsync(SessionId, null, null, Server, Ip, CancellationToken.None)).Outcome.ShouldBe(DeviceCodeOutcome.TooManyDevices);
    }

    [Test]
    public async Task A_pairing_over_the_limit_releases_the_code()
    {
        _options.Devices.MaxActiveDevices = 1;
        var code = await CodeAsync();
        await AddDeviceAsync("other");

        (await Pair(code)).Outcome.ShouldBe(DevicePairOutcome.TooManyDevices);
        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Waiting);
    }

    [Test]
    public async Task A_failing_pairing_step_never_leaves_the_code_reserved()
    {
        var code = await CodeAsync();
        var failing = Pairing(repository: new FailingRepository());

        await Should.ThrowAsync<InvalidOperationException>(() => failing.PairAsync(new DevicePairRequest(code, "Laptop", null, null), Client(Ip)));

        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Waiting);
        (await Pair(code, ip: "203.0.113.9")).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task A_brake_failure_after_the_device_is_stored_still_pairs_and_never_reopens_the_code()
    {
        var code = await CodeAsync();

        var result = await Pairing(brake: new ClearFailingBrake(new AuthThrottleRepository<DevicesTestDbContext>(_context))).PairAsync(
            new DevicePairRequest(code, "Laptop", null, null), Client(Ip));

        result.Outcome.ShouldBe(DevicePairOutcome.Paired);
        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Paired);
        (await _context.Set<PairedDevice>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_code_ended_while_its_device_is_written_hands_out_no_token_and_revokes_the_device()
    {
        var code = await CodeAsync();

        var result = await Pairing(repository: new ActingRepository(Repository(), () => ((IPairingCodeRevoker)_codes).EndAll())).PairAsync(
            new DevicePairRequest(code, "Laptop", null, null), Client(Ip));

        result.Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        result.Paired.ShouldBeNull();
        (await _context.Set<PairedDevice>().AsNoTracking().SingleAsync()).RevokedUtc.ShouldNotBeNull();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_code_cancelled_or_replaced_while_its_device_is_written_hands_out_no_token(bool replaced)
    {
        var code = await CodeAsync();
        Action during = replaced
            ? () => _codes.Create(1, SessionId, null, KcDevicesOptionsTests.ValidScope, Start.UtcDateTime, TimeSpan.FromMinutes(10))
            : () => _codes.Cancel(1);

        var result = await Pairing(repository: new ActingRepository(Repository(), during)).PairAsync(
            new DevicePairRequest(code, "Laptop", null, null), Client(Ip));

        result.Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        result.Paired.ShouldBeNull();
        (await _context.Set<PairedDevice>().AsNoTracking().SingleAsync()).RevokedUtc.ShouldNotBeNull();
    }

    [Test]
    public async Task Tries_refused_by_the_global_pause_never_charge_the_address_brake()
    {
        var code = await CodeAsync();
        (await Pair("0000-0000", ip: "198.51.100.1")).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        for (var refused = 0; refused < 10; refused++)
        {
            var paused = await Pair("0000-0000");
            paused.Outcome.ShouldBe(DevicePairOutcome.Throttled);
            paused.RetryAfter.ShouldNotBeNull().ShouldBeGreaterThan(TimeSpan.Zero);
        }

        (await _context.Set<AuthThrottleEntry>().AsNoTracking().CountAsync(row => row.Key.Contains("203.0.113"))).ShouldBe(0);
        _time.Advance(TimeSpan.FromSeconds(1));
        (await Pair(code)).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task A_failing_audit_of_a_burnt_code_never_breaks_the_try()
    {
        _options.Devices.MaxPairingFailures = 1;
        var code = await CodeAsync();

        var result = await Pairing(repository: new AuditFailingRepository(Repository())).PairAsync(
            new DevicePairRequest("0000-0000", "Laptop", null, null), Client(Ip));

        result.Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Burnt);
        _time.Advance(TimeSpan.FromSeconds(1));
        (await Pair(code, ip: "198.51.100.9")).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
    }

    [Test]
    public async Task Wrong_tries_burn_the_code_only_when_its_budget_is_spent_once_audited()
    {
        _options.Devices.MaxPairingFailures = 3;
        var code = await CodeAsync();
        for (var address = 1; address <= 3; address++)
        {
            (await Pair("0000-0000", ip: "198.51.100." + address)).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Burnt);
        (await Pair(code, ip: "198.51.100.9")).Outcome.ShouldBe(DevicePairOutcome.CodeInvalid);
        var audit = await _context.Set<DeviceEvent>().AsNoTracking().SingleAsync(row => row.Kind == DeviceEventKind.CodeBurnt);
        audit.DeviceId.ShouldBeNull();
    }

    [Test]
    public async Task A_flood_from_many_addresses_counts_one_wrong_try_per_second_and_never_burns_the_code()
    {
        _options.Devices.MaxPairingFailures = 3;
        var code = await CodeAsync();
        var outcomes = new List<DevicePairOutcome>();
        for (var address = 1; address <= 30; address++)
        {
            outcomes.Add((await Pair("0000-0000", ip: "198.51.100." + address)).Outcome);
        }

        outcomes.Count(outcome => outcome == DevicePairOutcome.CodeInvalid).ShouldBe(1);
        outcomes.Count(outcome => outcome == DevicePairOutcome.Throttled).ShouldBe(29);
        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Waiting);
        _time.Advance(TimeSpan.FromSeconds(1));
        (await Pair(code, ip: "198.51.100.200")).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task A_client_without_an_address_is_refused_before_anything_counts()
    {
        var code = await CodeAsync();

        (await Pair(code, ip: null)).Outcome.ShouldBe(DevicePairOutcome.AddressUnknown);

        Owner().CodeStatus().State.ShouldBe(PairingCodeState.Waiting);
        (await _context.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(0);
        (await Pair(code)).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task One_address_is_stopped_by_the_brake_even_with_the_right_code()
    {
        _options.Devices.MaxPairingFailures = 10;
        var code = await CodeAsync();
        for (var wrong = 0; wrong < 5; wrong++)
        {
            await Pair("0000-0000");
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        var refused = await Pair(code);

        refused.Outcome.ShouldBe(DevicePairOutcome.Throttled);
        refused.RetryAfter.ShouldNotBeNull().ShouldBeGreaterThan(TimeSpan.Zero);
        (await Pair(code, ip: "198.51.100.1")).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task A_bad_name_is_refused_without_counting_a_try()
    {
        var code = await CodeAsync();
        for (var bad = 0; bad < 6; bad++)
        {
            (await Pair(code, name: "  ")).Outcome.ShouldBe(DevicePairOutcome.InvalidName);
        }

        (await Pair(code, name: "Laptop")).Outcome.ShouldBe(DevicePairOutcome.Paired);
    }

    [Test]
    public async Task The_origin_rule_refuses_or_binds()
    {
        var code = await CodeAsync();
        (await Pair(code, origin: "chrome-extension://abc")).Outcome.ShouldBe(DevicePairOutcome.OriginRefused);
        _options.Devices.OriginMode = DeviceOriginMode.AllowList;
        _options.Devices.AllowedOrigins = ["chrome-extension://*"];
        (await Pair(code, origin: "https://evil.example")).Outcome.ShouldBe(DevicePairOutcome.OriginRefused);

        (await Pair(code, origin: "chrome-extension://abc")).Outcome.ShouldBe(DevicePairOutcome.Paired);

        (await _context.Set<PairedDevice>().AsNoTracking().SingleAsync()).Origin.ShouldBe("chrome-extension://abc");
    }

    [Test]
    public async Task Rename_and_revoke_write_their_audit_rows_once()
    {
        var id = await AddDeviceAsync("Laptop");

        (await Owner().RenameAsync(id, "Desk", Ip)).ShouldBe(DeviceRenameOutcome.Renamed);
        (await Owner().RenameAsync(id, "bad\u200Bname", Ip)).ShouldBe(DeviceRenameOutcome.InvalidLabel);
        (await Owner().RevokeAsync(id, Ip)).ShouldBeTrue();
        (await Owner().RevokeAsync(id, Ip)).ShouldBeTrue();
        (await Owner().RevokeAsync(Guid.NewGuid(), Ip)).ShouldBeFalse();
        (await Owner().RenameAsync(id, "Again", Ip)).ShouldBe(DeviceRenameOutcome.NotFound);

        var kinds = (await Owner().ListEventsAsync(1, 50, CancellationToken.None)).Select(row => row.Kind).ToList();
        kinds.ShouldBe([DeviceEventKind.Revoked, DeviceEventKind.Renamed], ignoreOrder: true);
        (await Owner().ListAsync(CancellationToken.None)).Single().ShouldSatisfyAllConditions(
            device => device.Label.ShouldBe("Desk"),
            device => device.State.ShouldBe(DeviceState.Revoked));
    }

    [Test]
    public async Task The_list_shows_the_state_last_use_and_address()
    {
        var id = await AddDeviceAsync("Laptop");
        await Repository().TouchAsync(id, Start.UtcDateTime.AddDays(1), "198.51.100.4", Start.UtcDateTime.AddDays(1).AddMinutes(-5), CancellationToken.None);

        var shown = (await Owner().ListAsync(CancellationToken.None)).Single();
        (shown.State, shown.LastUsedUtc, shown.LastSeenIp).ShouldBe((DeviceState.Active, Start.UtcDateTime.AddDays(1), "198.51.100.4"));

        _time.Advance(TimeSpan.FromDays(91));
        (await Owner().ListAsync(CancellationToken.None)).Single().State.ShouldBe(DeviceState.Expired);
    }

    [Test]
    public async Task The_last_use_is_written_at_most_once_per_interval()
    {
        var id = await AddDeviceAsync("Laptop");
        var first = Start.UtcDateTime.AddMinutes(1);
        await Repository().TouchAsync(id, first, "198.51.100.1", first.AddSeconds(-300), CancellationToken.None);

        var second = first.AddSeconds(299);
        await Repository().TouchAsync(id, second, "198.51.100.2", second.AddSeconds(-300), CancellationToken.None);

        var row = await _context.Set<PairedDevice>().AsNoTracking().SingleAsync();
        (row.LastUsedUtc, row.LastSeenIp).ShouldBe((first, "198.51.100.1"));
    }

    [Test]
    public async Task The_sweep_deletes_ended_devices_and_old_audit_rows_after_their_retention()
    {
        var revoked = await AddDeviceAsync("Revoked");
        await AddDeviceAsync("Active");
        await Owner().RevokeAsync(revoked, Ip);
        _time.Advance(TimeSpan.FromDays(31));
        var services = new ServiceCollection()
            .AddScoped<IPairedDeviceRepository>(_ => new PairedDeviceRepository<DevicesTestDbContext>(TestDatabase.CreateDevicesContext()))
            .BuildServiceProvider();
        var sweep = new DevicesSweepService(
            services.GetRequiredService<IServiceScopeFactory>(), Options.Create(_options), _time, NullLogger<DevicesSweepService>.Instance);

        (await sweep.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
        (await _context.Set<PairedDevice>().AsNoTracking().SingleAsync()).Name.ShouldBe("Active");
        (await _context.Set<DeviceEvent>().CountAsync()).ShouldBe(1);

        _time.Advance(TimeSpan.FromDays(150));
        await sweep.RunOnceAsync(CancellationToken.None);
        (await _context.Set<DeviceEvent>().CountAsync()).ShouldBe(0);
    }

    private async Task<string> CodeAsync(string? label = null, string? scope = null) =>
        (await Owner().CreateCodeAsync(SessionId, label, scope, Server, Ip, CancellationToken.None)).Created.ShouldNotBeNull().Code;

    private Task<DevicePairResult> Pair(string code, string name = "Laptop", string? os = null, string? arch = null, string? ip = Ip, string? origin = null) =>
        Pairing().PairAsync(new DevicePairRequest(code, name, os, arch), new DeviceClient(ip, origin, Server));

    private static DeviceClient Client(string ip) => new(ip, null, Server);

    private async Task<Guid> AddDeviceAsync(string name)
    {
        var device = new PairedDevice
        {
            Id = Guid.NewGuid(), OwnerId = 1, Name = name, TokenHash = KcTokenGenerator.Hash(Guid.NewGuid().ToString()), DisplaySuffix = "abcd",
            Scope = KcDevicesOptionsTests.ValidScope, CreatedUtc = _time.GetUtcNow().UtcDateTime,
        };
        _context.Add(device);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return device.Id;
    }

    private PairedDeviceRepository<DevicesTestDbContext> Repository() => new(_context);

    private DeviceService Owner() => new(Repository(), _codes, new SingleOwnerId(), Pseudonym(), Options.Create(_options), _time);

    private DeviceAddressPseudonym Pseudonym() =>
        new(new DeviceAuditKeyRepository<DevicesTestDbContext>(_context), _protection, _auditKey, _time, NullLogger<DeviceAddressPseudonym>.Instance);

    private DevicePairingService Pairing(IPairedDeviceRepository? repository = null, IAuthThrottleRepository? brake = null) =>
        new(repository ?? Repository(), _codes, brake ?? new AuthThrottleRepository<DevicesTestDbContext>(_context), Pseudonym(), Options.Create(_options),
            _time, NullLogger<DevicePairingService>.Instance);

    private sealed class FailingRepository : IPairedDeviceRepository
    {
        public Task<DeviceAddOutcome> AddAsync(PairedDevice device, Guid sessionId, int maxActive, DeviceExpiry expiry, DeviceEvent paired) =>
            throw new InvalidOperationException("database down");

        public Task<int> CountActiveAsync(int ownerId, DeviceExpiry expiry, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<PairedDevice?> FindActiveByHashAsync(string tokenHash, DeviceExpiry expiry, CancellationToken cancellationToken) =>
            Task.FromResult<PairedDevice?>(null);

        public Task TouchAsync(Guid id, DateTime usedUtc, string? ip, DateTime touchedBeforeUtc, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<PairedDevice>> ListAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PairedDevice>>([]);

        public Task<bool> RenameAsync(int ownerId, Guid id, string? label, DeviceEvent renamed) => Task.FromResult(false);

        public Task<bool> RevokeAsync(int ownerId, Guid id, DateTime revokedUtc, DeviceEvent revoked) => Task.FromResult(false);

        public Task AddEventsAsync(IReadOnlyList<DeviceEvent> events) => Task.CompletedTask;

        public Task<IReadOnlyList<DeviceEvent>> ListEventsAsync(int skip, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DeviceEvent>>([]);

        public Task<int> DeleteEndedAsync(DateTime revokedBeforeUtc, DeviceExpiry expiredAt, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<int> DeleteEventsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private sealed class ClearFailingBrake(IAuthThrottleRepository inner) : IAuthThrottleRepository
    {
        public Task<AuthThrottleReservation> ReservePasswordAsync(IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, int strikeBudget) =>
            inner.ReservePasswordAsync(counters, nowUtc, strikeBudget);

        public Task RememberGoodAddressAsync(string addressKey, DateTime nowUtc, TimeSpan keep) => inner.RememberGoodAddressAsync(addressKey, nowUtc, keep);

        public Task<AuthThrottleReservation> ReserveAsync(
            IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc) =>
            inner.ReserveAsync(counters, checkedOnly, nowUtc);

        public Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters) => throw new InvalidOperationException("brake down");

        public Task<int> ClearAllAsync() => inner.ClearAllAsync();

        public Task<int> DeleteStaleAsync(DateTime nowUtc, CancellationToken cancellationToken) => inner.DeleteStaleAsync(nowUtc, cancellationToken);
    }

    private sealed class AuditFailingRepository(IPairedDeviceRepository inner) : IPairedDeviceRepository
    {
        public Task<DeviceAddOutcome> AddAsync(PairedDevice device, Guid sessionId, int maxActive, DeviceExpiry expiry, DeviceEvent paired) =>
            inner.AddAsync(device, sessionId, maxActive, expiry, paired);

        public Task<int> CountActiveAsync(int ownerId, DeviceExpiry expiry, CancellationToken cancellationToken) =>
            inner.CountActiveAsync(ownerId, expiry, cancellationToken);

        public Task<PairedDevice?> FindActiveByHashAsync(string tokenHash, DeviceExpiry expiry, CancellationToken cancellationToken) =>
            inner.FindActiveByHashAsync(tokenHash, expiry, cancellationToken);

        public Task TouchAsync(Guid id, DateTime usedUtc, string? ip, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
            inner.TouchAsync(id, usedUtc, ip, touchedBeforeUtc, cancellationToken);

        public Task<IReadOnlyList<PairedDevice>> ListAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
            inner.ListAsync(ownerId, limit, cancellationToken);

        public Task<bool> RenameAsync(int ownerId, Guid id, string? label, DeviceEvent renamed) => inner.RenameAsync(ownerId, id, label, renamed);

        public Task<bool> RevokeAsync(int ownerId, Guid id, DateTime revokedUtc, DeviceEvent revoked) => inner.RevokeAsync(ownerId, id, revokedUtc, revoked);

        public Task AddEventsAsync(IReadOnlyList<DeviceEvent> events) => throw new InvalidOperationException("audit down");

        public Task<IReadOnlyList<DeviceEvent>> ListEventsAsync(int skip, int take, CancellationToken cancellationToken) =>
            inner.ListEventsAsync(skip, take, cancellationToken);

        public Task<int> DeleteEndedAsync(DateTime revokedBeforeUtc, DeviceExpiry expiredAt, CancellationToken cancellationToken) =>
            inner.DeleteEndedAsync(revokedBeforeUtc, expiredAt, cancellationToken);

        public Task<int> DeleteEventsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) => inner.DeleteEventsBeforeAsync(cutoffUtc, cancellationToken);
    }

    private sealed class ActingRepository(IPairedDeviceRepository inner, Action during) : IPairedDeviceRepository
    {
        public Task<DeviceAddOutcome> AddAsync(PairedDevice device, Guid sessionId, int maxActive, DeviceExpiry expiry, DeviceEvent paired)
        {
            during();
            return inner.AddAsync(device, sessionId, maxActive, expiry, paired);
        }

        public Task<int> CountActiveAsync(int ownerId, DeviceExpiry expiry, CancellationToken cancellationToken) =>
            inner.CountActiveAsync(ownerId, expiry, cancellationToken);

        public Task<PairedDevice?> FindActiveByHashAsync(string tokenHash, DeviceExpiry expiry, CancellationToken cancellationToken) =>
            inner.FindActiveByHashAsync(tokenHash, expiry, cancellationToken);

        public Task TouchAsync(Guid id, DateTime usedUtc, string? ip, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
            inner.TouchAsync(id, usedUtc, ip, touchedBeforeUtc, cancellationToken);

        public Task<IReadOnlyList<PairedDevice>> ListAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
            inner.ListAsync(ownerId, limit, cancellationToken);

        public Task<bool> RenameAsync(int ownerId, Guid id, string? label, DeviceEvent renamed) => inner.RenameAsync(ownerId, id, label, renamed);

        public Task<bool> RevokeAsync(int ownerId, Guid id, DateTime revokedUtc, DeviceEvent revoked) => inner.RevokeAsync(ownerId, id, revokedUtc, revoked);

        public Task AddEventsAsync(IReadOnlyList<DeviceEvent> events) => inner.AddEventsAsync(events);

        public Task<IReadOnlyList<DeviceEvent>> ListEventsAsync(int skip, int take, CancellationToken cancellationToken) =>
            inner.ListEventsAsync(skip, take, cancellationToken);

        public Task<int> DeleteEndedAsync(DateTime revokedBeforeUtc, DeviceExpiry expiredAt, CancellationToken cancellationToken) =>
            inner.DeleteEndedAsync(revokedBeforeUtc, expiredAt, cancellationToken);

        public Task<int> DeleteEventsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) => inner.DeleteEventsBeforeAsync(cutoffUtc, cancellationToken);
    }
}
