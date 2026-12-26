// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Uses up a recovery code and removes the owner's passkeys. Runs inside the transaction of the caller, which holds the lock of the owner
/// row, so the code, the passkeys and the session it opens change together or not at all.
/// </summary>
internal static class RecoveryCodeUse
{
    /// <param name="context">The app's database context, inside a transaction that holds the lock</param>
    /// <param name="id">The code</param>
    /// <param name="usedUtc">The moment</param>
    /// <param name="device">The device and address of the request, for the sign-in log</param>
    /// <returns>The names of the removed passkeys; null when the code was used before</returns>
    internal static async Task<IReadOnlyList<string>?> TryUseAsync(DbContext context, Guid id, DateTime usedUtc, SignInDevice device)
    {
        if (await context.Set<OwnerRecoveryCode>().Where(code => code.Id == id && code.UsedUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.UsedUtc, usedUtc), CancellationToken.None) != 1)
        {
            return null;
        }

        return await PasskeyRemoval.RemoveAllAsync(context, usedUtc, OwnerAuthMethod.PasswordRecoveryCode, device);
    }
}
