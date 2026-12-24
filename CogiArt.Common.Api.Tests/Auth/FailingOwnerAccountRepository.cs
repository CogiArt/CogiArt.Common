// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>An owner repository whose database cannot be reached.</summary>
internal sealed class FailingOwnerAccountRepository : IOwnerAccountRepository
{
    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) => throw new TimeoutException("database closed");

    public Task MarkSignInAtHouseAsync(DateTime nowUtc) => throw new TimeoutException("database closed");

    public Task<bool> TryAddAsync(OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes) => throw new TimeoutException("database closed");

    public Task<bool> SavePasswordAsync(long verifiedCredentialVersion, string passwordHash, DateTime changedUtc, Guid keptSessionId) => throw new TimeoutException("database closed");

    public Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash) => throw new TimeoutException("database closed");
}