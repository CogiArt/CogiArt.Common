// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// Stores the persistent sign-in brake. A reservation runs in one transaction under <see cref="AuthTables.ThrottleLockSql"/>, so two
/// reservations never read the same count. It takes no cancellation token on purpose: a client that hangs up after sending its guess is
/// counted all the same. A reservation reads the rows of the way's counters, refuses without writing anything while one of them is
/// locked (a flood against a locked way neither counts nor creates rows), and otherwise counts one failure on each.
/// The password way adds the strike rule, so a locked whole way never shuts the owner out: while it is locked, an address (IPv4, or an
/// IPv6 /64) without a running failure of its own may strike once per lock: its attempt is checked, its failure locks it
/// (<see cref="AuthThrottleCounters.StrikePolicy"/>), and a marker row (<c>pw:strike:&lt;address&gt;</c>, locked until the whole way's
/// lock ends) keeps it from striking again in that lock. A lock gives out at most <c>strikeBudget</c> strikes (row <c>pw:strikes</c>,
/// tied to the lock's end); after that only an address the owner signed in from lately may strike. Such addresses are rows
/// <c>pw:good:&lt;hmac&gt;</c>: the HMAC-SHA256 of the address key, keyed with the SHA-256 of the stored password hash (so they hold no
/// address text and a password change forgets them), held as a lock until their retention ends. Rows are detached afterwards.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AuthThrottleRepository<TContext>(TContext context) : IAuthThrottleRepository
    where TContext : DbContext
{
    private const int WholeWayIndex = 0;
    private const int AddressIndex = 1;

    public Task<AuthThrottleReservation> ReservePasswordAsync(IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, int strikeBudget) =>
        InTransactionAsync(async stored =>
        {
            await LoadAsync(stored, counters.Select(counter => counter.Key).ToList());
            if (AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(counters[WholeWayIndex].Key), nowUtc) is null)
            {
                return await CountOrRefuseAsync(stored, counters, [], nowUtc);
            }

            return await StrikeAsync(stored, counters, nowUtc, strikeBudget);
        });

    public Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc) =>
        InTransactionAsync(async stored =>
        {
            await LoadAsync(stored, counters.Concat(checkedOnly).Select(counter => counter.Key).ToList());
            return await CountOrRefuseAsync(stored, counters, checkedOnly, nowUtc);
        });

    public async Task RememberGoodAddressAsync(string addressKey, DateTime nowUtc, TimeSpan keep)
    {
        var none = CancellationToken.None;
        var passwordHash = await OwnerPasswordHashAsync();
        if (passwordHash is null)
        {
            return;
        }

        var key = GoodAddressKey(passwordHash, addressKey);
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        await context.Database.ExecuteSqlRawAsync(AuthTables.ThrottleLockSql, none);
        await context.Set<AuthThrottleEntry>().Where(entry => entry.Key == key).ExecuteDeleteAsync(none);
        var entry = new AuthThrottleEntry { Key = key, WindowStartUtc = nowUtc, LockedUntilUtc = nowUtc + keep };
        context.Set<AuthThrottleEntry>().Add(entry);
        try
        {
            await context.SaveChangesAsync(none);
            await transaction.CommitAsync(none);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
        }
    }

    public async Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters)
    {
        var keys = counters.Select(counter => counter.Key)
            .Concat(counters.Where(counter => counter.Scope == AuthThrottleScope.Address).Select(counter => AuthThrottleCounters.StrikeMarkerKey(counter.Key)))
            .Concat(counters.Any(counter => counter.Scope == AuthThrottleScope.PasswordPath) ? [AuthThrottleCounters.StrikeBudgetKey] : [])
            .ToList();
        await context.Set<AuthThrottleEntry>().Where(entry => keys.Contains(entry.Key)).ExecuteDeleteAsync(CancellationToken.None);
    }

    public Task<int> ClearAllAsync() => context.Set<AuthThrottleEntry>().ExecuteDeleteAsync(CancellationToken.None);

    public async Task<int> DeleteStaleAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var addressCutoff = nowUtc - AuthThrottleCounters.AddressPolicy.Window;
        var cutoff = nowUtc - AuthThrottleCounters.LongestWindow;
        var removed = 0;
        foreach (var prefix in AuthThrottleCounters.AddressKeyPrefixes)
        {
            removed += await Stale(nowUtc, addressCutoff).Where(entry => entry.Key.StartsWith(prefix)).ExecuteDeleteAsync(cancellationToken);
        }

        removed += await DeleteEndedSessionCountersAsync(cancellationToken);
        var forgotten = nowUtc - TimeSpan.FromDays(AuthThrottleDefaults.StepUpLevelDays);
        removed += await context.Set<AuthThrottleEntry>()
            .Where(entry => entry.LockLevel > 0 && entry.WindowStartUtc < forgotten
                && (entry.LockedUntilUtc == null || entry.LockedUntilUtc <= nowUtc)
                && entry.Key == AuthThrottleCounters.DerivedStepUpKey)
            .ExecuteDeleteAsync(cancellationToken);
        return removed + await Stale(nowUtc, cutoff).ExecuteDeleteAsync(cancellationToken);
    }

    // The counters of a session that is revoked or gone can never be counted on again.
    private async Task<int> DeleteEndedSessionCountersAsync(CancellationToken cancellationToken)
    {
        var stored = await context.Set<AuthThrottleEntry>()
            .Where(entry => entry.Key.StartsWith(AuthThrottleCounters.StepUpKeyPrefix)
                || entry.Key.StartsWith(AuthThrottleCounters.PasswordChangeKeyPrefix)
                || entry.Key.StartsWith(AuthThrottleCounters.PasskeyKeyPrefix))
            .Select(entry => entry.Key)
            .ToListAsync(cancellationToken);
        if (stored.Count == 0)
        {
            return 0;
        }

        var alive = await context.Set<OwnerSession>().Where(session => session.RevokedUtc == null).Select(session => session.Id)
            .ToListAsync(cancellationToken);
        var keep = alive.SelectMany(id => new[]
        {
            AuthThrottleCounters.SessionStepUpKey(id), AuthThrottleCounters.SessionPasswordChangeKey(id), AuthThrottleCounters.SessionPasskeyKey(id),
        }).ToHashSet(StringComparer.Ordinal);
        var ended = stored.Where(key => !keep.Contains(key)).ToList();
        return await context.Set<AuthThrottleEntry>().Where(entry => ended.Contains(entry.Key)).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>The row key of a remembered address: <c>pw:good:</c> and the HMAC-SHA256 of the address key under the password hash.</summary>
    /// <param name="passwordHash">The stored password hash of the owner</param>
    /// <param name="addressKey">The address counter key</param>
    internal static string GoodAddressKey(string passwordHash, string addressKey) =>
        AuthThrottleCounters.GoodAddressKeyPrefix + Convert.ToHexStringLower(
            HMACSHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)), Encoding.UTF8.GetBytes(addressKey)));

    private async Task<AuthThrottleReservation> StrikeAsync(
        Dictionary<string, AuthThrottleEntry> stored, IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, int strikeBudget)
    {
        var wholeWay = stored[counters[WholeWayIndex].Key];
        var lockEnd = wholeWay.LockedUntilUtc!.Value;
        var remaining = lockEnd - nowUtc;
        var address = counters[AddressIndex];
        var markerKey = AuthThrottleCounters.StrikeMarkerKey(address.Key);
        await LoadAsync(stored, [markerKey, AuthThrottleCounters.StrikeBudgetKey]);

        if (AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(address.Key), nowUtc) is { } addressLock)
        {
            return Refused(addressLock);
        }

        if (AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(markerKey), nowUtc) is not null
            || AuthThrottleRules.HasRunningFailures(stored.GetValueOrDefault(address.Key), address.Policy, nowUtc))
        {
            return Refused(remaining);
        }

        var budget = stored.GetValueOrDefault(AuthThrottleCounters.StrikeBudgetKey);
        var used = budget?.LockedUntilUtc == lockEnd ? budget.Failures : 0;
        if (used >= strikeBudget && !await IsGoodAddressAsync(stored, address.Key, nowUtc))
        {
            return Refused(remaining);
        }

        var locked = AuthThrottleRules.CountFailure(Row(stored, address.Key, nowUtc), AuthThrottleCounters.StrikePolicy, nowUtc);
        var marker = Row(stored, markerKey, nowUtc);
        marker.WindowStartUtc = nowUtc;
        marker.LockedUntilUtc = lockEnd;
        var budgetRow = Row(stored, AuthThrottleCounters.StrikeBudgetKey, nowUtc);
        budgetRow.Failures = used + 1;
        budgetRow.WindowStartUtc = nowUtc;
        budgetRow.LockedUntilUtc = lockEnd;
        await context.SaveChangesAsync(CancellationToken.None);
        return new AuthThrottleReservation(null, locked ? [address.Scope] : []);
    }

    private async Task<bool> IsGoodAddressAsync(Dictionary<string, AuthThrottleEntry> stored, string addressKey, DateTime nowUtc)
    {
        if (await OwnerPasswordHashAsync() is not { } passwordHash)
        {
            return false;
        }

        var key = GoodAddressKey(passwordHash, addressKey);
        await LoadAsync(stored, [key]);
        return AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(key), nowUtc) is not null;
    }

    private async Task<AuthThrottleReservation> CountOrRefuseAsync(
        Dictionary<string, AuthThrottleEntry> stored, IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc)
    {
        var longest = counters.Concat(checkedOnly)
            .Select(counter => AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(counter.Key), nowUtc))
            .Max();
        if (longest is not null)
        {
            return Refused(longest.Value);
        }

        var locked = counters.Where(counter => AuthThrottleRules.CountFailure(Row(stored, counter.Key, nowUtc), counter.Policy, nowUtc))
            .Select(counter => counter.Scope)
            .ToList();
        await context.SaveChangesAsync(CancellationToken.None);
        return new AuthThrottleReservation(null, locked);
    }

    private static AuthThrottleReservation Refused(TimeSpan retryAfter) => new(retryAfter, []);

    private AuthThrottleEntry Row(Dictionary<string, AuthThrottleEntry> stored, string key, DateTime nowUtc)
    {
        if (!stored.TryGetValue(key, out var entry))
        {
            entry = new AuthThrottleEntry { Key = key, WindowStartUtc = nowUtc };
            context.Set<AuthThrottleEntry>().Add(entry);
            stored[key] = entry;
        }

        return entry;
    }

    private async Task LoadAsync(Dictionary<string, AuthThrottleEntry> stored, IReadOnlyList<string> keys)
    {
        var missing = keys.Where(key => !stored.ContainsKey(key)).ToList();
        var rows = await context.Set<AuthThrottleEntry>().Where(entry => missing.Contains(entry.Key)).ToListAsync(CancellationToken.None);
        rows.ForEach(row => stored[row.Key] = row);
    }

    private Task<string?> OwnerPasswordHashAsync() =>
        context.Set<OwnerAccount>().AsNoTracking()
            .Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .Select(owner => owner.PasswordHash)
            .FirstOrDefaultAsync(CancellationToken.None);

    private IQueryable<AuthThrottleEntry> Stale(DateTime nowUtc, DateTime windowStartedBeforeUtc) =>
        context.Set<AuthThrottleEntry>().Where(entry => entry.LockLevel == 0
            && (entry.LockedUntilUtc == null || entry.LockedUntilUtc <= nowUtc)
            && entry.WindowStartUtc < windowStartedBeforeUtc);

    private async Task<AuthThrottleReservation> InTransactionAsync(Func<Dictionary<string, AuthThrottleEntry>, Task<AuthThrottleReservation>> reserve)
    {
        var none = CancellationToken.None;
        var stored = new Dictionary<string, AuthThrottleEntry>(StringComparer.Ordinal);
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(none);
            await context.Database.ExecuteSqlRawAsync(AuthTables.ThrottleLockSql, none);
            var reservation = await reserve(stored);
            await transaction.CommitAsync(none);
            return reservation;
        }
        finally
        {
            foreach (var entry in stored.Values)
            {
                context.Entry(entry).State = EntityState.Detached;
            }
        }
    }
}