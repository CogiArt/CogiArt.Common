// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Stores the owner's second factor (ported from the reference app). Accepting a step is a single conditional update; using a recovery
/// code is one too, in one transaction with the removal of the passkeys; enabling, disabling and replacing run in one transaction that first takes the lock of the owner row (<see cref="OwnerCredentials"/>,
/// the same lock a new session takes). All three raise the credential version.
/// </summary>
/// <param name="context">The app's database context</param>
public sealed class OwnerSecondFactorRepository<TContext>(TContext context, IPairingCodeRevoker? pairingCodes = null) : IOwnerSecondFactorRepository
    where TContext : DbContext
{
    private DbSet<OwnerAccount> Owners => context.Set<OwnerAccount>();

    private DbSet<OwnerRecoveryCode> Codes => context.Set<OwnerRecoveryCode>();

    public async Task<bool> TryAcceptTotpStepAsync(long step) =>
        await Owners
            .Where(owner => owner.Id == SingleOwnerId.OwnerId && owner.TotpEnrolledUtc != null && (owner.TotpLastStep == null || owner.TotpLastStep < step))
            .ExecuteUpdateAsync(setters => setters.SetProperty(owner => owner.TotpLastStep, step), CancellationToken.None) == 1;

    public async Task<bool> EnableTotpAsync(
        long verifiedCredentialVersion, string protectedSecret, long confirmedStep, DateTime enrolledUtc, IReadOnlyList<OwnerRecoveryCode> recoveryCodes,
        Guid keptSessionId)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, keptSessionId, enrolledUtc))
        {
            return false;
        }

        await Owners.Where(owner => owner.Id == SingleOwnerId.OwnerId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.ProtectedTotpSecret, protectedSecret)
                    .SetProperty(owner => owner.TotpLastStep, confirmedStep)
                    .SetProperty(owner => owner.TotpEnrolledUtc, enrolledUtc),
                none);
        await OwnerCredentials.RaiseAsync(context);
        await WriteRecoveryCodesAsync(recoveryCodes);
        await RevokeOthersAsync(enrolledUtc, keptSessionId);
        await context.Set<OwnerSession>()
            .Where(session => session.Id == keptSessionId && session.AuthMethod != OwnerAuthMethod.Linked
                && session.AuthMethod != OwnerAuthMethod.EmergencyLink)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.AuthMethod, OwnerAuthMethod.PasswordTotp), none);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<bool> DisableTotpAsync(long verifiedCredentialVersion, DateTime disabledUtc, Guid keptSessionId)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, keptSessionId, disabledUtc))
        {
            return false;
        }

        var changed = await Owners.Where(owner => owner.Id == SingleOwnerId.OwnerId && owner.TotpEnrolledUtc != null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(owner => owner.ProtectedTotpSecret, (string?)null)
                    .SetProperty(owner => owner.TotpLastStep, (long?)null)
                    .SetProperty(owner => owner.TotpEnrolledUtc, (DateTime?)null),
                none);
        if (changed != 1)
        {
            return false;
        }

        await OwnerCredentials.RaiseAsync(context);
        await Codes.ExecuteDeleteAsync(none);
        await RevokeOthersAsync(disabledUtc, keptSessionId);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<bool> ReplaceRecoveryCodesAsync(
        long verifiedCredentialVersion, IReadOnlyList<OwnerRecoveryCode> recoveryCodes, DateTime replacedUtc, Guid sessionId)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        if (!await OwnerCredentials.LockAsync(context, verifiedCredentialVersion, sessionId, replacedUtc)
            || !await Owners.AnyAsync(owner => owner.Id == SingleOwnerId.OwnerId && owner.TotpEnrolledUtc != null, none))
        {
            return false;
        }

        await OwnerCredentials.RaiseAsync(context);
        await WriteRecoveryCodesAsync(recoveryCodes);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<IReadOnlyList<OwnerRecoveryCode>> ListUnusedRecoveryCodesAsync(CancellationToken cancellationToken) =>
        await Codes.AsNoTracking().Where(code => code.UsedUtc == null).ToListAsync(cancellationToken);

    public async Task<bool> TryUseRecoveryCodeAsync(Guid id, DateTime usedUtc, SignInDevice? device = null)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        // The lock adding a passkey takes as well: one that is being added is either removed here or added after the way back.
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, SingleOwnerId.OwnerId).ToListAsync(none);
        if (await Codes.Where(code => code.Id == id && code.UsedUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.UsedUtc, usedUtc), none) != 1)
        {
            return false;
        }

        await PasskeyRemoval.RemoveAllAsync(context, usedUtc, OwnerAuthMethod.PasswordRecoveryCode, device);
        await transaction.CommitAsync(none);
        return true;
    }

    private async Task WriteRecoveryCodesAsync(IReadOnlyList<OwnerRecoveryCode> recoveryCodes)
    {
        await Codes.ExecuteDeleteAsync(CancellationToken.None);
        Codes.AddRange(recoveryCodes);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            foreach (var code in recoveryCodes)
            {
                context.Entry(code).State = EntityState.Detached;
            }
        }
    }

    private async Task RevokeOthersAsync(DateTime revokedUtc, Guid keptSessionId)
    {
        await context.Set<OwnerSession>().Where(session => session.Id != keptSessionId && session.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedUtc, revokedUtc), CancellationToken.None);
        await PairedDeviceLifecycle.RevokeAllAsync(context, revokedUtc, pairingCodes);
    }
}