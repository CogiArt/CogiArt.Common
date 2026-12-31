// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// Stores the sign-in log: adds rows (detached afterwards), lists a page or the newest events that matter, newest first, tells
/// whether a reset of the sign-in is recent, deletes rows older than a cut-off.
/// </summary>
public interface ISignInEventRepository
{
    Task AddAsync(SignInEvent entry);

    Task<SignInEventPage> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    /// <param name="count">How many rows at most</param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>The newest succeeded events that matter (<see cref="SignInEventImportance"/>), however many other rows are newer</returns>
    Task<IReadOnlyList<SignInEvent>> ListImportantAsync(int count, CancellationToken cancellationToken);

    /// <param name="successesAfter">From this many succeeded rows newer than the reset on, it no longer counts</param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>True while the newest reset of the sign-in has fewer succeeded rows after it</returns>
    Task<bool> HasRecentResetAsync(int successesAfter, CancellationToken cancellationToken);

    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}