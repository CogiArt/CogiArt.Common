// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// Stores the sign-in log: adds rows (detached afterwards), lists a page newest first, deletes rows older than a cut-off.
/// </summary>
public interface ISignInEventRepository
{
    Task AddAsync(SignInEvent entry);

    Task<SignInEventPage> ListAsync(int page, int pageSize, CancellationToken cancellationToken);

    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}