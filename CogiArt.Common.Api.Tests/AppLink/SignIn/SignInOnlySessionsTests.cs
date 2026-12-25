// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Tests.Testing;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>What the source can and cannot do to the sessions of an app that takes only the sign-in.</summary>
[TestFixture]
public sealed class SignInOnlySessionsTests
{
    private static readonly Guid Link = Guid.NewGuid();

    private FakeAppSessions _app = null!;
    private SignInOnlySessions _sessions = null!;
    private DateTime _start;
    private ManualTimeProvider _time = null!;
    private SignInAttemptStore _attempts = null!;

    [SetUp]
    public void SetUp()
    {
        _app = new FakeAppSessions();
        _start = _app.Now;
        _time = new ManualTimeProvider(new DateTimeOffset(_start, TimeSpan.Zero));
        _attempts = new SignInAttemptStore();
        _sessions = new SignInOnlySessions(
            _app, new FakeOwnSignOutRepository(), null!, new FakeEmergencyLinkAppRepository(), _attempts, _time);
    }

    [TearDown]
    public void TearDown() => _attempts.Dispose();

    private async Task<(Guid Own, Guid Derived)> OpenBothAsync()
    {
        var own = await _app.OpenOwnAsync();
        var derived = Guid.NewGuid();
        await _app.AddDerivedAsync(_app.NewRequest(), derived, DateTime.MaxValue, (await _app.OwnerStampAsync(default))!);
        return (own, derived);
    }

    [Test]
    public async Task A_revoked_link_ends_derived_sessions_only()
    {
        var (own, derived) = await OpenBothAsync();
        _app.Now = DateTime.UtcNow;

        await _sessions.RevokeForLinkAsync();

        (await _app.IsActiveAsync(derived)).ShouldBeFalse();
        (await _app.IsActiveAsync(own)).ShouldBeTrue();
    }

    [Test]
    public async Task Pairing_takes_over_an_old_sign_out_without_ending_own_sessions()
    {
        var (own, _) = await OpenBothAsync();

        await _sessions.SignedOutEverywhereAsync(Link, _start.AddMinutes(5));
        await _sessions.SignedOutEverywhereAsync(Link, _start.AddMinutes(5).AddSeconds(4));

        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        _app.OwnEnds.ShouldBeEmpty();
    }

    [Test]
    public async Task A_signal_repeated_with_every_answer_ends_own_sessions_once()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        var (own, derived) = await OpenBothAsync();
        var signal = _start.AddMinutes(1);
        _app.Now = signal.AddSeconds(2);

        foreach (var jitter in new[] { 0, 3, -2, 1, 5 })
        {
            await _sessions.SignedOutEverywhereAsync(Link, signal.AddSeconds(jitter));
        }

        (await _app.IsActiveAsync(own)).ShouldBeFalse();
        (await _app.IsActiveAsync(derived)).ShouldBeFalse();
        _app.OwnEnds.Count.ShouldBe(1);
        _app.Kept.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_signal_within_a_day_keeps_own_sessions_and_says_so_once()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        await _sessions.SignedOutEverywhereAsync(Link, _start);
        var (own, derived) = await OpenBothAsync();
        var second = _start.AddHours(2);
        _app.Now = second;

        await _sessions.SignedOutEverywhereAsync(Link, second);
        await _sessions.SignedOutEverywhereAsync(Link, second.AddSeconds(2));

        (await _app.IsActiveAsync(own)).ShouldBeTrue();
        (await _app.IsActiveAsync(derived)).ShouldBeFalse();
        _app.Kept.ShouldBe([second]);
    }

    [Test]
    public async Task A_source_that_signals_all_the_time_cannot_keep_the_owner_out()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        await _sessions.SignedOutEverywhereAsync(Link, _start);
        for (var minute = 1; minute <= 60; minute++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await _sessions.SignedOutEverywhereAsync(Link, _start.AddMinutes(minute));
        }

        _app.OwnEnds.Count.ShouldBe(1);
        _app.Kept.Count.ShouldBe(1);
    }

    [Test]
    public async Task After_a_day_the_next_signal_ends_own_sessions_again()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        await _sessions.SignedOutEverywhereAsync(Link, _start);
        _time.Advance(TimeSpan.FromHours(23));
        await _sessions.SignedOutEverywhereAsync(Link, _start.AddHours(23));
        _time.Advance(TimeSpan.FromHours(2));
        await _sessions.SignedOutEverywhereAsync(Link, _start.AddHours(25));

        _app.OwnEnds.ShouldBe([_start, _start.AddHours(25)]);
    }

    [Test]
    public async Task The_day_counts_on_the_apps_clock_not_on_what_the_source_says()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        await _sessions.SignedOutEverywhereAsync(Link, _start);

        await _sessions.SignedOutEverywhereAsync(Link, _start.AddDays(3));

        _app.OwnEnds.Count.ShouldBe(1);
    }

    [Test]
    public async Task Another_link_starts_anew()
    {
        await _sessions.SignedOutEverywhereAsync(Link, null);
        await _sessions.SignedOutEverywhereAsync(Guid.NewGuid(), _start.AddHours(1));

        _app.OwnEnds.ShouldBeEmpty();
    }
}
