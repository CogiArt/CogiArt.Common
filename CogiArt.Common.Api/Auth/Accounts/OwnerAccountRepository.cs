// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// Stores the single owner row. The fixed primary key turns a second insert into a unique violation, which is reported as false. A
/// password change locks the row (<see cref="OwnerCredentials"/>), raises its credential version and revokes every other session in one
/// transaction. A rehash of the same password leaves the number as it is.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class OwnerAccountRepository<TContext>(TContext context, IPairingCodeRevoker? pairingCodes = null) : IOwnerAccountRepository
    where TContext : DbContext
{
    public async Task MarkSignInAtHouseAsync(DateTime nowUtc)
    {
        var marked = await context.Set<OwnerAccount>().Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.SignInAtHouse, true), CancellationToken.None);
        if (marked == 0)
        {
            var owner = new OwnerAccount
            {
                Id = SingleOwnerId.OwnerId, SignInAtHouse = true, CreatedUtc = nowUtc, PasswordChangedUtc = nowUtc,
            };
            context.Set<OwnerAccount>().Add(owner);
            await context.SaveChangesAsync(CancellationToken.None);
            context.Entry(owner).State = EntityState.Detached;
        }
    }

    public Task<OwnerAccount?> FindAsync(CancellationToken cancellationToken) =>
        context.Set<OwnerAccount>().AsNoTracking().FirstOrDefaultAsync(owner => owner.Id == SingleOwnerId.OwnerId, cancellationToken);

    public async Task<bool> TryAddAsync(OwnerAccount owner, IReadOnlyList<OwnerRecoveryCode> recoveryCodes)
    {
        var none = CancellationToken.None;
        if (await context.Set<OwnerAccount>().AnyAsync(none))
        {
            return false;
        }

        context.Set<OwnerAccount>().Add(owner);
        context.Set<OwnerRecoveryCode>().AddRange(recoveryCodes);
        try
        {
            await context.SaveChangesAsync(none);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
        finally
        {
            context.ChangeTracker.Clear();
        }
    }

    public async Task<bool> SavePasswordAsync(long verifiedCredentialVersion, string passwordHash, DateTime changedUtc, Guid keptSessionId)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, keptSessionId, changedUtc))
        {
            return false;
        }

        await context.Set<OwnerAccount>().Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, passwordHash).SetProperty(owner => owner.PasswordChangedUtc, changedUtc), none);
        await OwnerCredentials.RaiseAsync(context);
        await context.Set<OwnerSession>()
            .Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, changedUtc), none);
        await PairedDeviceLifecycle.RevokeAllAsync(context, changedUtc, pairingCodes);
        await OwnerNoticeWriter.WriteAsync(context, OwnerSecurityNoticeKind.PasswordChanged, changedUtc);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<bool> SavePasswordHashAsync(string verifiedPasswordHash, string passwordHash) =>
        await context.Set<OwnerAccount>()
            .Where(owner => owner.Id == SingleOwnerId.OwnerId && owner.PasswordHash == verifiedPasswordHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.PasswordHash, passwordHash), CancellationToken.None) == 1;
}