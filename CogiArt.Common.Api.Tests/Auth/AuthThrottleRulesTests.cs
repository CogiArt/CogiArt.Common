// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Throttle;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The rule set of one brake counter, ported with the reference app's tests: the failure that reaches the limit locks and restarts the
/// count, old failures are forgotten, the password way escalates (doubling up to 24 hours, the level survives quiet time) only in the
/// server mode, and the strike policy locks at the first failure.
/// </summary>
[TestFixture]
public class AuthThrottleRulesTests
{
    private static readonly DateTime Start = new(2026, 12, 5, 8, 0, 0, DateTimeKind.Utc);
    private static readonly AuthThrottlePolicy Address = AuthThrottleCounters.AddressPolicy;
    private static readonly AuthThrottlePolicy PasswordPath = AuthThrottleCounters.PasswordPathPolicy;
    private static readonly TimeSpan FirstLock = TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes);
    private static readonly TimeSpan MaxLock = TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathMaxLockHours);

    [Test]
    public void The_failure_that_reaches_the_limit_locks_the_address_for_fifteen_minutes_and_restarts_the_count()
    {
        var entry = new AuthThrottleEntry();
        for (var attempt = 1; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            AuthThrottleRules.CountFailure(entry, Address, Start).ShouldBeFalse();
        }

        AuthThrottleRules.CountFailure(entry, Address, Start).ShouldBeTrue();

        entry.LockedUntilUtc.ShouldBe(Start.AddMinutes(AuthThrottleDefaults.AddressLockMinutes));
        entry.Failures.ShouldBe(0);
        entry.LockLevel.ShouldBe(0);
        AuthThrottleRules.RemainingLock(entry, Start).ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        AuthThrottleRules.RemainingLock(entry, entry.LockedUntilUtc!.Value).ShouldBeNull();
    }

    [Test]
    public void Failures_older_than_the_window_are_forgotten()
    {
        var entry = new AuthThrottleEntry();
        for (var attempt = 1; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            AuthThrottleRules.CountFailure(entry, Address, Start);
        }

        var later = Start + Address.Window;

        AuthThrottleRules.CountFailure(entry, Address, later).ShouldBeFalse();
        entry.Failures.ShouldBe(1);
        entry.WindowStartUtc.ShouldBe(later);
        AuthThrottleRules.HasRunningFailures(entry, Address, later).ShouldBeTrue();
        AuthThrottleRules.HasRunningFailures(entry, Address, later + Address.Window).ShouldBeFalse();
    }

    [Test]
    public void An_unknown_counter_is_not_locked()
    {
        AuthThrottleRules.RemainingLock(null, Start).ShouldBeNull();
        AuthThrottleRules.RemainingLock(new AuthThrottleEntry(), Start).ShouldBeNull();
        AuthThrottleRules.HasRunningFailures(null, Address, Start).ShouldBeFalse();
    }

    [Test]
    public void The_password_way_doubles_every_lock_after_the_first_up_to_twenty_four_hours_and_keeps_its_level()
    {
        var entry = new AuthThrottleEntry();
        var now = Start;
        for (var attempt = 1; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            AuthThrottleRules.CountFailure(entry, PasswordPath, now).ShouldBeFalse();
        }

        var expected = new[] { 1, 2, 4, 8, 16, 32, 64, 96, 96 }.Select(factor => factor == 96 ? MaxLock : FirstLock * factor).ToList();
        foreach (var duration in expected)
        {
            AuthThrottleRules.CountFailure(entry, PasswordPath, now).ShouldBeTrue();
            entry.LockedUntilUtc.ShouldBe(now + duration);
            now = entry.LockedUntilUtc!.Value + PasswordPath.Window;
        }

        entry.LockLevel.ShouldBeGreaterThan(0);
    }

    [Test]
    public void A_lock_level_survives_a_long_quiet_time_so_the_first_later_failure_locks_at_once()
    {
        var entry = new AuthThrottleEntry { LockLevel = 1, WindowStartUtc = Start, LockedUntilUtc = Start + FirstLock };
        var muchLater = Start.AddDays(180);

        AuthThrottleRules.CountFailure(entry, PasswordPath, muchLater).ShouldBeTrue();

        entry.LockedUntilUtc.ShouldBe(muchLater + FirstLock * 2);
        entry.LockLevel.ShouldBe(2);
    }

    [Test]
    public void The_lock_level_stops_growing_at_the_longest_lock()
    {
        AuthThrottleRules.LockDuration(PasswordPath, int.MaxValue).ShouldBe(MaxLock);
        var entry = new AuthThrottleEntry { LockLevel = 50 };

        AuthThrottleRules.CountFailure(entry, PasswordPath, Start).ShouldBeTrue();

        entry.LockLevel.ShouldBe(50);
        entry.LockedUntilUtc.ShouldBe(Start + MaxLock);
    }

    [Test]
    public void A_plain_counter_never_escalates()
    {
        AuthThrottleRules.LockDuration(Address, 5).ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        AuthThrottleRules.LockDuration(AuthThrottleCounters.LocalPasswordPathPolicy, 5)
            .ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));
    }

    [Test]
    public void The_strike_policy_locks_an_address_at_its_first_failure_for_an_hour()
    {
        var entry = new AuthThrottleEntry();

        AuthThrottleRules.CountFailure(entry, AuthThrottleCounters.StrikePolicy, Start).ShouldBeTrue();

        entry.LockedUntilUtc.ShouldBe(Start.AddMinutes(AuthThrottleDefaults.StrikeLockMinutes));
        AuthThrottleDefaults.StrikeLockMinutes.ShouldBe(60);
    }
}