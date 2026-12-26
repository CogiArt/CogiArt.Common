// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The server-side sessions: a sign-in opens a new random id whose hash only is stored, and only while the password hash it was checked
/// against is still stored; the session of the cookie the sign-in came with is ended; over ten active sessions the longest unused one
/// gives way; a session ends after 48 hours idle or 7 days at most, a revocation takes effect at the next request; the last use is
/// written at most once a minute; a step-up renews only the freshness; the sweep deletes sessions ended 30 days ago.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerSessionRepositoryTests
{
    private const string Hash = "stored-hash";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.7");
    private long _version;
    private ManualTimeProvider _time = null!;
    private AuthTestDbContext _context = null!;
    private OwnerSessionRepository<AuthTestDbContext> _sessions = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _context = TestDatabase.CreateAuthContext();
        _sessions = new OwnerSessionRepository<AuthTestDbContext>(_context);
        var owner = new OwnerAccount { Id = 1, PasswordHash = Hash, CreatedUtc = Start.UtcDateTime, PasswordChangedUtc = Start.UtcDateTime };
        _context.Add(owner);
        await _context.SaveChangesAsync();
        _version = owner.CredentialVersion;
        _context.ChangeTracker.Clear();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [Test]
    public async Task A_sign_in_opens_a_session_whose_hash_only_is_stored_and_that_validates()
    {
        var opened = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null)).ShouldNotBeNull();

        var row = await _context.Set<OwnerSession>().AsNoTracking().SingleAsync();
        row.TokenHash.ShouldBe(OwnerSessionTokens.Hash(opened.PlainToken));
        row.TokenHash.ShouldNotContain(opened.PlainToken);
        row.IdleExpiresUtc.ShouldBe(Start.UtcDateTime.AddHours(48));
        row.AbsoluteExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(7));
        row.CreatedIp.ShouldBe("203.0.113.7");
        (await Validator().ValidateAsync(opened.PlainToken, CancellationToken.None)).ShouldNotBeNull().Id.ShouldBe(opened.Id);
        opened.ToString().ShouldNotContain(opened.PlainToken);
    }

    [Test]
    public async Task A_session_is_active_until_it_is_revoked_or_its_idle_end_passes()
    {
        var opened = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null)).ShouldNotBeNull();
        var now = Start.UtcDateTime;

        (await _sessions.IsActiveAsync(opened.Id, now, CancellationToken.None)).ShouldBeTrue();
        (await _sessions.IsActiveAsync(opened.Id, now.AddHours(48), CancellationToken.None)).ShouldBeFalse();
        (await _sessions.IsActiveAsync(Guid.NewGuid(), now, CancellationToken.None)).ShouldBeFalse();
        await _sessions.RevokeAsync(opened.Id, now);
        (await _sessions.IsActiveAsync(opened.Id, now, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_password_only_session_is_refused_under_the_lock_once_the_owner_has_an_authenticator()
    {
        await _context.Set<OwnerAccount>().ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.ProtectedTotpSecret, "protected")
            .SetProperty(owner => owner.TotpEnrolledUtc, Start.UtcDateTime));

        (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null)).ShouldBeNull();
        (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordTotp, Device, null)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_sign_in_checked_against_another_number_opens_nothing()
    {
        (await Issuer().OpenAsync(_version + 1, OwnerAuthMethod.Password, Device, null)).ShouldBeNull();
        (await _context.Set<OwnerSession>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_with_a_valid_cookie_ends_that_session()
    {
        var first = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;

        var second = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, first.Id))!;

        (await Validator().ValidateAsync(first.PlainToken, CancellationToken.None)).ShouldBeNull();
        (await Validator().ValidateAsync(second.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task The_eleventh_session_pushes_out_the_longest_unused_one()
    {
        var opened = new List<OpenedOwnerSession>();
        for (var index = 0; index < 11; index++)
        {
            opened.Add((await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!);
            _time.Advance(TimeSpan.FromMinutes(2));
        }

        (await Validator().ValidateAsync(opened[0].PlainToken, CancellationToken.None)).ShouldBeNull();
        (await Validator().ValidateAsync(opened[1].PlainToken, CancellationToken.None)).ShouldNotBeNull();
        (await _context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null)).ShouldBe(10);
    }

    [Test]
    public async Task A_session_ends_after_two_idle_days_and_after_seven_days_at_most()
    {
        var idle = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;
        _time.Advance(TimeSpan.FromHours(48));
        (await Validator().ValidateAsync(idle.PlainToken, CancellationToken.None)).ShouldBeNull();

        var busy = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;
        for (var day = 0; day < 6; day++)
        {
            _time.Advance(TimeSpan.FromDays(1));
            (await Validator().ValidateAsync(busy.PlainToken, CancellationToken.None)).ShouldNotBeNull();
        }

        _time.Advance(TimeSpan.FromDays(1));
        (await Validator().ValidateAsync(busy.PlainToken, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_last_use_is_written_at_most_once_a_minute()
    {
        var opened = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;
        _time.Advance(TimeSpan.FromSeconds(30));
        await Validator().ValidateAsync(opened.PlainToken, CancellationToken.None);
        (await Row()).LastSeenUtc.ShouldBe(Start.UtcDateTime);

        _time.Advance(TimeSpan.FromSeconds(31));
        await Validator().ValidateAsync(opened.PlainToken, CancellationToken.None);
        (await Row()).LastSeenUtc.ShouldBe(Start.UtcDateTime.AddSeconds(61));
    }

    [Test]
    public async Task A_revoked_session_is_refused_at_the_next_request_and_a_step_up_renews_only_the_freshness()
    {
        var opened = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;
        _time.Advance(TimeSpan.FromMinutes(20));

        (await _sessions.RenewAuthenticationAsync(opened.Id, _time.GetUtcNow().UtcDateTime)).ShouldBeTrue();
        var renewed = await Row();
        renewed.AuthenticatedUtc.ShouldBe(Start.UtcDateTime.AddMinutes(20));
        renewed.AbsoluteExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(7));

        (await _sessions.RevokeAsync(opened.Id, _time.GetUtcNow().UtcDateTime)).ShouldBeTrue();
        (await Validator().ValidateAsync(opened.PlainToken, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_sweep_deletes_sessions_that_ended_thirty_days_ago()
    {
        var ended = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;
        await _sessions.RevokeAsync(ended.Id, Start.UtcDateTime);
        _time.Advance(TimeSpan.FromDays(31));
        var current = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;

        (await _sessions.DeleteEndedBeforeAsync(_time.GetUtcNow().UtcDateTime.AddDays(-30), CancellationToken.None)).ShouldBe(1);
        (await Row()).Id.ShouldBe(current.Id);
    }

    [Test]
    public async Task The_restriction_is_fixed_at_the_open_and_reaches_the_validated_session()
    {
        var restricted = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true))!;
        var free = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null))!;

        (await Validator().ValidateAsync(restricted.PlainToken, CancellationToken.None)).ShouldNotBeNull().RecoveryRestricted.ShouldBeTrue();
        (await Validator().ValidateAsync(free.PlainToken, CancellationToken.None)).ShouldNotBeNull().RecoveryRestricted.ShouldBeFalse();
    }

    [Test]
    public async Task Enabling_the_authenticator_in_a_restricted_session_keeps_it_restricted()
    {
        var restricted = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true))!;
        var factors = new OwnerSecondFactorRepository<AuthTestDbContext>(_context);

        (await factors.EnableTotpAsync(_version, "protected", 1, Start.UtcDateTime, [], restricted.Id)).ShouldBeTrue();

        var row = await Row();
        row.AuthMethod.ShouldBe(OwnerAuthMethod.PasswordTotp);
        row.RecoveryRestricted.ShouldBeTrue();
    }

    [Test]
    public async Task A_restricted_sign_in_pushes_out_only_restricted_sessions()
    {
        var owner = new List<OpenedOwnerSession>();
        for (var index = 0; index < 9; index++)
        {
            owner.Add((await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!);
            _time.Advance(TimeSpan.FromMinutes(2));
        }

        var firstRestricted = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true))!;
        _time.Advance(TimeSpan.FromMinutes(2));
        var secondRestricted = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true));

        secondRestricted.ShouldNotBeNull();
        (await Validator().ValidateAsync(firstRestricted.PlainToken, CancellationToken.None)).ShouldBeNull();
        foreach (var session in owner)
        {
            (await Validator().ValidateAsync(session.PlainToken, CancellationToken.None)).ShouldNotBeNull();
        }
    }

    [Test]
    public async Task A_restricted_sign_in_is_refused_when_only_unrestricted_sessions_could_give_way()
    {
        var owner = new List<OpenedOwnerSession>();
        for (var index = 0; index < 10; index++)
        {
            owner.Add((await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!);
            _time.Advance(TimeSpan.FromMinutes(2));
        }

        (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true)).ShouldBeNull();
        (await _context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null)).ShouldBe(10);
    }

    [Test]
    public async Task A_recovery_code_that_was_used_meanwhile_opens_nothing_and_ends_nothing()
    {
        var own = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Password, Device, null))!;

        (await Issuer().OpenAsync(
            _version, OwnerAuthMethod.PasswordRecoveryCode, Device, null, recoveryRestricted: true, recoveryCodeId: Guid.NewGuid())).ShouldBeNull();

        (await Validator().ValidateAsync(own.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task A_sign_in_from_the_house_leaves_no_own_sign_in_and_ends_the_own_sessions_only(bool setting, bool marked)
    {
        await HoldOwnSignInAsync(marked);
        var own = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordTotp, Device, null))!;
        var earlier = (await Issuer(atHouse: false).OpenAsync(_version, OwnerAuthMethod.Linked, Device, null, recoveryRestricted: true))!;

        var opened = (await Issuer(setting).OpenAsync(_version, OwnerAuthMethod.Linked, Device, null)).ShouldNotBeNull();

        await ShouldHoldNoOwnSignInAsync(_version + 1);
        (await Validator().ValidateAsync(own.PlainToken, CancellationToken.None)).ShouldBeNull();
        (await Validator().ValidateAsync(earlier.PlainToken, CancellationToken.None)).ShouldNotBeNull();
        (await Validator().ValidateAsync(opened.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_later_sign_in_from_the_house_changes_nothing_more()
    {
        await HoldOwnSignInAsync(marked: true);
        var first = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Linked, Device, null))!;
        var before = await OwnerAsync();

        var second = (await Issuer().OpenAsync(_version + 1, OwnerAuthMethod.Linked, Device, null)).ShouldNotBeNull();

        (await OwnerAsync()).ShouldBeEquivalentTo(before);
        (await Validator().ValidateAsync(first.PlainToken, CancellationToken.None)).ShouldNotBeNull();
        (await Validator().ValidateAsync(second.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [TestCase(OwnerAuthMethod.Linked, true, true)]
    [TestCase(OwnerAuthMethod.EmergencyLink, true, true)]
    [TestCase(OwnerAuthMethod.EmergencyLink, false, true)]
    [TestCase(OwnerAuthMethod.PasswordTotp, false, true)]
    [TestCase(OwnerAuthMethod.Linked, false, false)]
    [TestCase(OwnerAuthMethod.PasswordTotp, false, false)]
    public async Task Any_other_session_leaves_the_own_sign_in_as_it_is(OwnerAuthMethod method, bool restricted, bool marked)
    {
        await HoldOwnSignInAsync(marked);
        var own = (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordTotp, Device, null))!;
        var before = await OwnerAsync();

        (await Issuer().OpenAsync(_version, method, Device, null, restricted)).ShouldNotBeNull();

        (await OwnerAsync()).ShouldBeEquivalentTo(before);
        (await _context.Set<OwnerRecoveryCode>().CountAsync()).ShouldBe(1);
        (await Validator().ValidateAsync(own.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task Sessions_that_end_with_the_own_sign_in_take_no_place_from_one_of_the_house()
    {
        await HoldOwnSignInAsync(marked: true);
        var house = (await Issuer().OpenAsync(_version, OwnerAuthMethod.Linked, Device, null, recoveryRestricted: true))!;
        for (var index = 0; index < 9; index++)
        {
            _time.Advance(TimeSpan.FromMinutes(2));
            (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordTotp, Device, null)).ShouldNotBeNull();
        }

        (await Issuer().OpenAsync(_version, OwnerAuthMethod.Linked, Device, null)).ShouldNotBeNull();

        (await Validator().ValidateAsync(house.PlainToken, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_sign_in_from_the_house_that_began_beside_the_first_one_opens_too()
    {
        await HoldOwnSignInAsync(marked: true);
        (await AddLinkedAsync(_version, ownSignInSeen: true)).ShouldBeTrue();

        (await AddLinkedAsync(_version, ownSignInSeen: true)).ShouldBeTrue();

        await ShouldHoldNoOwnSignInAsync(_version + 1);
        (await _context.Set<OwnerSession>().CountAsync(session => session.RevokedUtc == null)).ShouldBe(2);
    }

    [Test]
    public async Task A_sign_in_with_the_password_that_began_beside_the_first_one_from_the_house_opens_nothing()
    {
        await HoldOwnSignInAsync(marked: true);
        (await AddLinkedAsync(_version, ownSignInSeen: true)).ShouldBeTrue();

        (await Issuer().OpenAsync(_version, OwnerAuthMethod.PasswordTotp, Device, null)).ShouldBeNull();
        (await AddAsync(OwnerAuthMethod.PasswordTotp, _version, ownSignInSeen: true)).ShouldBeFalse();
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public async Task Signing_out_everywhere_ends_a_sign_in_from_the_house_under_way(bool removedBefore, bool ownSignInSeen)
    {
        await HoldOwnSignInAsync(marked: true);
        if (removedBefore)
        {
            (await AddLinkedAsync(_version, ownSignInSeen: true)).ShouldBeTrue();
        }

        await _sessions.RevokeOthersAsync(null, Start.UtcDateTime);

        (await AddLinkedAsync(_version, ownSignInSeen)).ShouldBeFalse();
    }

    [Test]
    public async Task Signing_out_everywhere_ends_a_sign_in_from_the_house_that_found_no_own_sign_in()
    {
        await HoldOwnSignInAsync(marked: true);
        (await AddLinkedAsync(_version, ownSignInSeen: true)).ShouldBeTrue();
        await _sessions.RevokeOthersAsync(null, Start.UtcDateTime);

        (await AddLinkedAsync(_version + 1, ownSignInSeen: false)).ShouldBeFalse();
    }

    [Test]
    public void Freshness_lasts_fifteen_minutes()
    {
        OwnerSessionDefaults.IsFresh(Start.UtcDateTime, Start.UtcDateTime.AddMinutes(15)).ShouldBeTrue();
        OwnerSessionDefaults.IsFresh(Start.UtcDateTime, Start.UtcDateTime.AddMinutes(15).AddSeconds(1)).ShouldBeFalse();
    }

    [Test]
    public void A_proof_from_the_future_is_fresh_only_within_the_difference_of_two_clocks()
    {
        OwnerSessionDefaults.IsFresh(Start.UtcDateTime.AddSeconds(60), Start.UtcDateTime).ShouldBeTrue();
        OwnerSessionDefaults.IsFresh(Start.UtcDateTime.AddSeconds(61), Start.UtcDateTime).ShouldBeFalse();
    }

    private OwnerSessionIssuer Issuer() => new(_sessions, _time);

    private OwnerSessionIssuer Issuer(bool atHouse) => new(
        new OwnerSessionRepository<AuthTestDbContext>(
            _context, options: Options.Create(new CogiArtCommonOptions { Auth = { SignInAtHouse = atHouse } })),
        _time);

    private Task<bool> AddLinkedAsync(long version, bool ownSignInSeen) => AddAsync(OwnerAuthMethod.Linked, version, ownSignInSeen);

    private Task<bool> AddAsync(OwnerAuthMethod method, long version, bool ownSignInSeen) =>
        _sessions.AddAsync(
            new OwnerSession
            {
                Id = Guid.NewGuid(), OwnerId = 1, TokenHash = OwnerSessionTokens.New().Hash, AuthMethod = method,
                CreatedUtc = Start.UtcDateTime, LastSeenUtc = Start.UtcDateTime, AuthenticatedUtc = Start.UtcDateTime,
                IdleExpiresUtc = Start.UtcDateTime.AddHours(1), AbsoluteExpiresUtc = Start.UtcDateTime.AddHours(1),
            },
            version, OwnerSessionDefaults.MaxActive, null, ownSignInSeen);

    private async Task HoldOwnSignInAsync(bool marked)
    {
        await _context.Set<OwnerAccount>().ExecuteUpdateAsync(setters => setters
            .SetProperty(owner => owner.SignInAtHouse, marked)
            .SetProperty(owner => owner.ProtectedTotpSecret, "protected")
            .SetProperty(owner => owner.TotpLastStep, 1)
            .SetProperty(owner => owner.TotpEnrolledUtc, Start.UtcDateTime));
        _context.Add(new OwnerRecoveryCode { Id = Guid.NewGuid(), OwnerId = 1, CodeHash = "code", CreatedUtc = Start.UtcDateTime });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private Task<OwnerAccount> OwnerAsync() => _context.Set<OwnerAccount>().AsNoTracking().SingleAsync();

    private async Task ShouldHoldNoOwnSignInAsync(long version)
    {
        var owner = await OwnerAsync();
        owner.PasswordHash.ShouldBeEmpty();
        owner.ProtectedTotpSecret.ShouldBeNull();
        owner.TotpLastStep.ShouldBeNull();
        owner.TotpEnrolledUtc.ShouldBeNull();
        owner.SignInAtHouse.ShouldBeTrue();
        owner.CredentialVersion.ShouldBe(version);
        (await _context.Set<OwnerRecoveryCode>().AnyAsync()).ShouldBeFalse();
    }

    private OwnerSessionValidator Validator() => new(_sessions, _time);

    private async Task<OwnerSession> Row()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerSession>().SingleAsync(session => session.RevokedUtc == null);
    }
}