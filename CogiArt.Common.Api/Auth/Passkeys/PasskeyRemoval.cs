// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// Removes every passkey of the owner when they come back in on a recovery way or the house takes over the
/// sign-in, and writes one <see cref="SignInEventKind.PasskeyRemoved"/>
/// row when there was one. Runs inside the transaction of the caller, so the way back and the removal hold together. An app without the
/// table has nothing to remove.
/// </summary>
internal static class PasskeyRemoval
{
    /// <param name="context">The app's database context, inside a transaction</param>
    /// <param name="occurredUtc">The moment</param>
    /// <param name="method">The way back in, when one applies</param>
    /// <param name="device">The device and address of the request; null for a command on the computer</param>
    /// <returns>The names of the removed passkeys, for the notices after the commit</returns>
    internal static async Task<IReadOnlyList<string>> RemoveAllAsync(DbContext context, DateTime occurredUtc, OwnerAuthMethod? method, SignInDevice? device)
    {
        if (context.Model.FindEntityType(typeof(OwnerPasskey)) is null)
        {
            return [];
        }

        var names = await context.Set<OwnerPasskey>().OrderBy(passkey => passkey.CreatedUtc).Select(passkey => passkey.Name)
            .ToListAsync(CancellationToken.None);
        if (await context.Set<OwnerPasskey>().ExecuteDeleteAsync(CancellationToken.None) == 0)
        {
            return [];
        }

        var entry = new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = occurredUtc,
            Kind = SignInEventKind.PasskeyRemoved,
            Outcome = SignInEventOutcome.Succeeded,
            Method = method,
            Ip = device?.Ip,
            DevicePlatform = device?.Platform ?? DevicePlatform.Unknown,
            DeviceBrowser = device?.Browser ?? DeviceBrowser.Other,
        };
        context.Add(entry);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            context.Entry(entry).State = EntityState.Detached;
        }

        return names;
    }
}
