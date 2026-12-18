// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Auth.Throttle;

/// <summary>
/// Stores the persistent sign-in brake. A reservation runs in one transaction under <see cref="AuthTables.ThrottleLockSql"/>, so two
/// reservations never read the same count. It takes no cancellation token on purpose: a client that hangs up after sending its guess is
/// counted all the same. A reservation reads the rows of the way's counters, refuses without writing anything while one of them is
/// locked (a flood against a locked way neither counts nor creates rows), and otherwise counts one failure on each. The password way adds
/// the strike rule: while the whole way is locked, an address without a running failure of its own is let through and counted with
/// <see cref="AuthThrottleCounters.StrikePolicy"/> (its failure locks it), the whole-way counter is not counted; an address with a running
/// failure is refused. Rows are detached afterwards, so none stays attached to the scoped context. A removal is a single delete.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class AuthThrottleRepository<TContext>(TContext context) : IAuthThrottleRepository
    where TContext : DbContext
{
    private const int WholeWayIndex = 0;
    private const int AddressIndex = 1;

    public Task<AuthThrottleReservation> ReservePasswordAsync(IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc) =>
        ReserveCoreAsync(counters, [], nowUtc, strikeRule: true);

    public Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc) =>
        ReserveCoreAsync(counters, checkedOnly, nowUtc, strikeRule: false);

    public async Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters)
    {
        var keys = counters.Select(counter => counter.Key).ToList();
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

        return removed + await Stale(nowUtc, cutoff).ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<AuthThrottleEntry> Stale(DateTime nowUtc, DateTime windowStartedBeforeUtc) =>
        context.Set<AuthThrottleEntry>().Where(entry => entry.LockLevel == 0
            && (entry.LockedUntilUtc == null || entry.LockedUntilUtc <= nowUtc)
            && entry.WindowStartUtc < windowStartedBeforeUtc);

    private async Task<AuthThrottleReservation> ReserveCoreAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc, bool strikeRule)
    {
        var keys = counters.Concat(checkedOnly).Select(counter => counter.Key).ToList();
        var touched = new List<AuthThrottleEntry>();
        var none = CancellationToken.None;
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(none);
            await context.Database.ExecuteSqlRawAsync(AuthTables.ThrottleLockSql, none);
            var stored = await context.Set<AuthThrottleEntry>()
                .Where(entry => keys.Contains(entry.Key))
                .ToDictionaryAsync(entry => entry.Key, StringComparer.Ordinal, none);
            touched.AddRange(stored.Values);

            var plan = Plan(counters, checkedOnly, stored, nowUtc, strikeRule);
            if (plan.RetryAfter is not null)
            {
                await transaction.CommitAsync(none);
                return new AuthThrottleReservation(plan.RetryAfter, []);
            }

            var locked = new List<AuthThrottleScope>();
            foreach (var (counter, policy) in plan.Counted)
            {
                if (!stored.TryGetValue(counter.Key, out var entry))
                {
                    entry = new AuthThrottleEntry { Key = counter.Key, WindowStartUtc = nowUtc };
                    context.Set<AuthThrottleEntry>().Add(entry);
                    touched.Add(entry);
                }

                if (AuthThrottleRules.CountFailure(entry, policy, nowUtc))
                {
                    locked.Add(counter.Scope);
                }
            }

            await context.SaveChangesAsync(none);
            await transaction.CommitAsync(none);
            return new AuthThrottleReservation(null, locked);
        }
        finally
        {
            foreach (var entry in touched)
            {
                context.Entry(entry).State = EntityState.Detached;
            }
        }
    }

    private static (TimeSpan? RetryAfter, IReadOnlyList<(AuthThrottleCounter Counter, AuthThrottlePolicy Policy)> Counted) Plan(
        IReadOnlyList<AuthThrottleCounter> counters,
        IReadOnlyList<AuthThrottleCounter> checkedOnly,
        Dictionary<string, AuthThrottleEntry> stored,
        DateTime nowUtc,
        bool strikeRule)
    {
        TimeSpan? Remaining(AuthThrottleCounter counter) => AuthThrottleRules.RemainingLock(stored.GetValueOrDefault(counter.Key), nowUtc);

        if (strikeRule && Remaining(counters[WholeWayIndex]) is { } wholeWay)
        {
            var address = counters[AddressIndex];
            var addressEntry = stored.GetValueOrDefault(address.Key);
            if (Remaining(address) is { } addressLock)
            {
                return (addressLock, []);
            }

            if (AuthThrottleRules.HasRunningFailures(addressEntry, address.Policy, nowUtc))
            {
                return (wholeWay, []);
            }

            return (null, [(address, AuthThrottleCounters.StrikePolicy)]);
        }

        var longest = counters.Concat(checkedOnly).Select(Remaining).Max();
        return longest is not null ? (longest, []) : (null, counters.Select(counter => (counter, counter.Policy)).ToList());
    }
}