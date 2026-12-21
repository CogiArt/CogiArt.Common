// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// Self-committing access to the persistent sign-in brake (<c>auth_throttle</c>). An attempt is counted as failed when it is reserved,
/// before the secret is checked, so parallel attempts cannot slip past a limit; a success removes the counters of its way. No method that
/// counts or clears takes a cancellation token: a reservation must stand even when the client hangs up.
/// </summary>
public interface IAuthThrottleRepository
{
    /// <summary>Reserves one attempt on the password way (whole way first, then the address) with the strike rule.</summary>
    /// <param name="strikeBudget">How many strikes one lock of the whole way gives out to addresses the owner was not seen at</param>
    Task<AuthThrottleReservation> ReservePasswordAsync(IReadOnlyList<AuthThrottleCounter> counters, DateTime nowUtc, int strikeBudget);

    /// <summary>Remembers the address of a successful sign-in (as a keyed hash) for <paramref name="keep"/>; it may strike beyond the budget.</summary>
    /// <param name="addressKey">The address counter key of the sign-in</param>
    Task RememberGoodAddressAsync(string addressKey, DateTime nowUtc, TimeSpan keep);

    /// <summary>
    /// Reserves one attempt on every counter of a way: refused while any of <paramref name="counters"/> or <paramref name="checkedOnly"/>
    /// is locked (nothing counted), otherwise each of <paramref name="counters"/> counts one failure.
    /// </summary>
    Task<AuthThrottleReservation> ReserveAsync(
        IReadOnlyList<AuthThrottleCounter> counters, IReadOnlyList<AuthThrottleCounter> checkedOnly, DateTime nowUtc);

    /// <summary>Removes the counters of a way after a success on it, the lock level included.</summary>
    Task ClearAsync(IReadOnlyList<AuthThrottleCounter> counters);

    /// <summary>Removes every counter (the owner reset).</summary>
    Task<int> ClearAllAsync();

    /// <summary>Removes rows that hold nothing any more: address rows after their window, the rest after a day; never a locked or levelled row.</summary>
    Task<int> DeleteStaleAsync(DateTime nowUtc, CancellationToken cancellationToken);
}