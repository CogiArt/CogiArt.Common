// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Throttle;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The persistent brake in the database. A reservation counts before the secret is checked; a locked counter refuses without counting or
/// creating a row. The whole password way never shuts the owner out: while it is locked, an address without a running failure of its
/// own is still let through on one strike (its failure locks it for an hour), and an address with a running failure is refused. A
/// success removes the counters of its way; the sweep removes address rows after their own window and other rows after a day, never a
/// locked or levelled row. Against a spray from many addresses: an address strikes at most once per lock of the whole way (an IPv6
/// /64 is one address), and only a small budget of strikes per lock is given out; after it only an address the owner signed in from
/// within the last 30 days (stored as a keyed hash) may still strike.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuthThrottleRepositoryTests
{
    private const string Attacker = "203.0.113.7";
    private const string Owner = "198.51.100.20";
    private const int Budget = 10;
    private static readonly DateTime Start = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_fifth_failure_locks_the_address_and_the_sixth_attempt_is_refused_without_a_count()
    {
        for (var attempt = 1; attempt < 5; attempt++)
        {
            (await ReserveAsync(Attacker, Start)).RetryAfter.ShouldBeNull();
        }

        var fifth = await ReserveAsync(Attacker, Start);
        fifth.RetryAfter.ShouldBeNull();
        fifth.LockedScopes.ShouldBe([AuthThrottleScope.Address]);

        var sixth = await ReserveAsync(Attacker, Start.AddMinutes(1));
        sixth.RetryAfter.ShouldBe(TimeSpan.FromMinutes(14));
        (await Row("pw:global")).Failures.ShouldBe(5);
    }

    [Test]
    public async Task A_refused_attempt_creates_no_row()
    {
        await SeedAsync(new AuthThrottleEntry { Key = "pw:ip:" + Attacker, WindowStartUtc = Start, LockedUntilUtc = Start.AddMinutes(10) });

        (await ReserveAsync(Attacker, Start)).RetryAfter.ShouldNotBeNull();

        await using var context = TestDatabase.CreateAuthContext();
        (await context.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task While_the_whole_way_is_locked_a_fresh_address_is_let_through_on_one_strike()
    {
        await LockWholeWayAsync();

        var owner = await ReserveAsync(Owner, Start);

        owner.RetryAfter.ShouldBeNull();
        owner.LockedScopes.ShouldBe([AuthThrottleScope.Address]);
        (await Row("pw:ip:" + Owner)).LockedUntilUtc.ShouldBe(Start.AddMinutes(60));
        (await Row("pw:global")).Failures.ShouldBe(0);
        (await ReserveAsync(Owner, Start.AddMinutes(1))).RetryAfter.ShouldBe(TimeSpan.FromMinutes(59));
    }

    [Test]
    public async Task While_the_whole_way_is_locked_an_address_with_a_running_failure_is_refused()
    {
        await SeedAsync(new AuthThrottleEntry { Key = "pw:ip:" + Attacker, Failures = 1, WindowStartUtc = Start.AddMinutes(-5) });
        await LockWholeWayAsync();

        var attempt = await ReserveAsync(Attacker, Start);

        attempt.RetryAfter.ShouldBe(TimeSpan.FromMinutes(15));
        (await Row("pw:ip:" + Attacker)).Failures.ShouldBe(1);
    }

    [Test]
    public async Task An_old_failure_outside_the_address_window_does_not_cost_the_strike()
    {
        await SeedAsync(new AuthThrottleEntry { Key = "pw:ip:" + Owner, Failures = 2, WindowStartUtc = Start.AddMinutes(-20) });
        await LockWholeWayAsync();

        (await ReserveAsync(Owner, Start)).RetryAfter.ShouldBeNull();
    }

    [Test]
    public async Task A_success_removes_the_counters_of_its_way()
    {
        await LockWholeWayAsync();
        await ReserveAsync(Owner, Start);

        await using var context = TestDatabase.CreateAuthContext();
        await new AuthThrottleRepository<AuthTestDbContext>(context).ClearAsync(AuthThrottleCounters.ForPassword(Owner, serverMode: true));

        (await context.Set<AuthThrottleEntry>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_sweep_removes_address_rows_after_their_window_and_other_rows_after_a_day()
    {
        await SeedAsync(
            new AuthThrottleEntry { Key = "pw:ip:old", Failures = 1, WindowStartUtc = Start.AddMinutes(-16) },
            new AuthThrottleEntry { Key = "pw:ip:new", Failures = 1, WindowStartUtc = Start.AddMinutes(-5) },
            new AuthThrottleEntry { Key = "pw:ip:locked", WindowStartUtc = Start.AddHours(-2), LockedUntilUtc = Start.AddMinutes(5) },
            new AuthThrottleEntry { Key = "pw:global", Failures = 3, WindowStartUtc = Start.AddHours(-2) },
            new AuthThrottleEntry { Key = "stepup:session:old", Failures = 1, WindowStartUtc = Start.AddHours(-25) },
            new AuthThrottleEntry { Key = "pw:levelled", LockLevel = 2, WindowStartUtc = Start.AddDays(-30) });

        await using var context = TestDatabase.CreateAuthContext();
        var removed = await new AuthThrottleRepository<AuthTestDbContext>(context).DeleteStaleAsync(Start, CancellationToken.None);

        removed.ShouldBe(2);
        (await context.Set<AuthThrottleEntry>().Select(entry => entry.Key).ToListAsync())
            .ShouldBe(["pw:ip:new", "pw:ip:locked", "pw:global", "pw:levelled"], ignoreOrder: true);
    }

    [Test]
    public async Task A_spray_from_a_thousand_addresses_gets_at_most_the_strike_budget()
    {
        await LockWholeWayAsync();

        var allowed = 0;
        for (var host = 0; host < 1000; host++)
        {
            if ((await ReserveAsync($"10.{host / 250}.{host % 250}.1", Start)).RetryAfter is null)
            {
                allowed++;
            }
        }

        allowed.ShouldBe(Budget);
    }

    [Test]
    public async Task A_known_address_of_the_owner_still_strikes_after_the_budget()
    {
        await SeedOwnerAsync();
        await RememberAsync(Owner, Start.AddDays(-10));
        await LockWholeWayAsync();
        for (var host = 0; host < Budget; host++)
        {
            (await ReserveAsync($"10.0.0.{host + 1}", Start)).RetryAfter.ShouldBeNull();
        }

        (await ReserveAsync("10.0.1.1", Start)).RetryAfter.ShouldNotBeNull();
        (await ReserveAsync(Owner, Start)).RetryAfter.ShouldBeNull();
    }

    [Test]
    public async Task An_address_remembered_too_long_ago_or_under_another_password_is_not_known()
    {
        await SeedOwnerAsync();
        await RememberAsync(Owner, Start.AddDays(-31));
        await RememberAsync(Attacker, Start.AddDays(-1));
        await using (var context = TestDatabase.CreateAuthContext())
        {
            await context.Set<OwnerAccount>().ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, "changed"));
        }

        await LockWholeWayAsync();
        for (var host = 0; host < Budget; host++)
        {
            await ReserveAsync($"10.0.0.{host + 1}", Start);
        }

        (await ReserveAsync(Owner, Start)).RetryAfter.ShouldNotBeNull();
        (await ReserveAsync(Attacker, Start)).RetryAfter.ShouldNotBeNull();
    }

    [Test]
    public async Task The_same_address_cannot_strike_twice_in_one_lock()
    {
        await SeedAsync(new AuthThrottleEntry { Key = "pw:global", WindowStartUtc = Start, LockedUntilUtc = Start.AddHours(4), LockLevel = 3 });
        (await ReserveAsync(Owner, Start)).RetryAfter.ShouldBeNull();

        var later = Start.AddMinutes(90);
        (await ReserveAsync(Owner, later)).RetryAfter.ShouldBe(Start.AddHours(4) - later);
    }

    [Test]
    public async Task Rotating_inside_one_ipv6_network_counts_as_one_address()
    {
        await LockWholeWayAsync();

        (await ReserveAsync("2001:db8:1:2::1", Start)).RetryAfter.ShouldBeNull();
        (await ReserveAsync("2001:db8:1:2:aaaa:bbbb:cccc:dddd", Start)).RetryAfter.ShouldNotBeNull();
        (await ReserveAsync("2001:db8:1:3::1", Start)).RetryAfter.ShouldBeNull();
    }

    [Test]
    public async Task A_new_lock_of_the_whole_way_gives_a_new_budget()
    {
        await SeedAsync(new AuthThrottleEntry { Key = "pw:strikes", Failures = Budget, WindowStartUtc = Start.AddDays(-1), LockedUntilUtc = Start.AddDays(-1) });
        await LockWholeWayAsync();

        (await ReserveAsync(Owner, Start)).RetryAfter.ShouldBeNull();
    }

    [Test]
    public async Task The_remembered_address_holds_no_address_text()
    {
        await SeedOwnerAsync();
        await RememberAsync(Owner, Start);

        await using var context = TestDatabase.CreateAuthContext();
        var key = (await context.Set<AuthThrottleEntry>().SingleAsync()).Key;
        key.ShouldStartWith("pw:good:");
        key.ShouldNotContain(Owner);
        key.Length.ShouldBe("pw:good:".Length + 64);
    }

    private static async Task<AuthThrottleReservation> ReserveAsync(string address, DateTime now)
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await new AuthThrottleRepository<AuthTestDbContext>(context)
            .ReservePasswordAsync(AuthThrottleCounters.ForPassword(address, serverMode: true), now, Budget);
    }

    private static async Task RememberAsync(string address, DateTime now)
    {
        await using var context = TestDatabase.CreateAuthContext();
        await new AuthThrottleRepository<AuthTestDbContext>(context)
            .RememberGoodAddressAsync(AuthThrottleCounters.AddressKey(address), now, TimeSpan.FromDays(30));
    }

    private static Task SeedOwnerAsync() =>
        SeedAsync(new OwnerAccount { Id = 1, PasswordHash = "owner-hash", CreatedUtc = Start, PasswordChangedUtc = Start });

    private static Task LockWholeWayAsync() =>
        SeedAsync(new AuthThrottleEntry { Key = "pw:global", WindowStartUtc = Start, LockedUntilUtc = Start.AddMinutes(15), LockLevel = 1 });

    private static async Task SeedAsync(params object[] entries)
    {
        await using var context = TestDatabase.CreateAuthContext();
        context.AddRange(entries);
        await context.SaveChangesAsync();
    }

    private static async Task<AuthThrottleEntry> Row(string key)
    {
        await using var context = TestDatabase.CreateAuthContext();
        return (await context.Set<AuthThrottleEntry>().SingleOrDefaultAsync(entry => entry.Key == key)).ShouldNotBeNull();
    }
}
