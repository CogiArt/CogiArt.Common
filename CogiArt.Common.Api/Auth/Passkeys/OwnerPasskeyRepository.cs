// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>Stores the owner's passkeys (see <see cref="IOwnerPasskeyRepository"/>).</summary>
/// <param name="context">The app's database context</param>
public sealed class OwnerPasskeyRepository<TContext>(TContext context) : IOwnerPasskeyRepository
    where TContext : DbContext
{
    private DbSet<OwnerPasskey> Passkeys => context.Set<OwnerPasskey>();

    public async Task<IReadOnlyList<OwnerPasskey>> ListAsync(CancellationToken cancellationToken) =>
        await Passkeys.AsNoTracking().OrderBy(passkey => passkey.CreatedUtc).ThenBy(passkey => passkey.Id).ToListAsync(cancellationToken);

    public Task<bool> AnyAsync(CancellationToken cancellationToken) => Passkeys.AnyAsync(cancellationToken);

    public Task<OwnerPasskey?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken) =>
        Passkeys.AsNoTracking().FirstOrDefaultAsync(passkey => passkey.CredentialId == credentialId, cancellationToken);

    public Task<int> CountWaysBackAsync(CancellationToken cancellationToken) =>
        context.Set<OwnerRecoveryCode>().CountAsync(code => code.UsedUtc != null, cancellationToken);

    public async Task<PasskeyChange> AddAsync(OwnerPasskey passkey, long verifiedCredentialVersion, int waysBack, Guid sessionId)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, sessionId, passkey.CreatedUtc))
        {
            return PasskeyChange.Moved;
        }

        // Read under the lock a way back takes as well.
        if (await CountWaysBackAsync(none) != waysBack)
        {
            return PasskeyChange.ChallengeEnded;
        }

        if (await Passkeys.CountAsync(none) >= PasskeyDefaults.MaxPasskeys
            || await Passkeys.AnyAsync(known => known.CredentialId == passkey.CredentialId, none))
        {
            return PasskeyChange.LimitReached;
        }

        Passkeys.Add(passkey);
        try
        {
            await context.SaveChangesAsync(none);
        }
        finally
        {
            context.Entry(passkey).State = EntityState.Detached;
        }

        await transaction.CommitAsync(none);
        return PasskeyChange.Done;
    }

    public async Task<PasskeyChange> RemoveAsync(Guid id, long verifiedCredentialVersion, Guid sessionId, DateTime nowUtc)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, sessionId, nowUtc))
        {
            return PasskeyChange.Moved;
        }

        if (await Passkeys.Where(passkey => passkey.Id == id).ExecuteDeleteAsync(none) != 1)
        {
            return PasskeyChange.NotFound;
        }

        await transaction.CommitAsync(none);
        return PasskeyChange.Done;
    }

    public async Task<bool> RecordUseAsync(Guid id, long expectedSignCount, long newSignCount, DateTime usedUtc) =>
        await Passkeys.Where(passkey => passkey.Id == id && passkey.SignCount == expectedSignCount)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(passkey => passkey.SignCount, newSignCount).SetProperty(passkey => passkey.LastUsedUtc, usedUtc),
                CancellationToken.None) == 1;
}
