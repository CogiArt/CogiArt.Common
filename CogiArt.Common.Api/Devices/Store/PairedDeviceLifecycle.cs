// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Devices.Pairing;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The Devices side of the owner's sign-in steps, called inside their transactions and a no-op when the app's model has no Devices
/// tables. <see cref="RevokeAllAsync"/> (password change, authenticator confirmed or removed) takes the pairing lock first, ends every open
/// pairing code (a pairing that is writing its device right now learns it and revokes that device), revokes every device and writes one
/// audit row per revoked device and per ended code (no address: the step is the owner's, not the device's). <see cref="DeleteAllAsync"/>
/// (the owner reset) ends every code, deletes every device and keeps the audit.
/// </summary>
internal static class PairedDeviceLifecycle
{
    /// <param name="context">The app's database context, inside the step's transaction</param>
    /// <param name="revokedUtc">The moment of the step</param>
    /// <param name="pairingCodes">The open pairing codes, ended in the same step; null without the Devices area</param>
    internal static async Task RevokeAllAsync(DbContext context, DateTime revokedUtc, IPairingCodeRevoker? pairingCodes)
    {
        if (context.Model.FindEntityType(typeof(PairedDevice)) is null)
        {
            pairingCodes?.EndAll();
            return;
        }

        var none = CancellationToken.None;
        await context.Database.ExecuteSqlRawAsync(DevicesTables.LockSql, none);
        var endedCodes = pairingCodes?.EndAll() ?? 0;
        var active = await context.Set<PairedDevice>().AsNoTracking().Where(device => device.RevokedUtc == null)
            .Select(device => new { device.Id, device.Name }).ToListAsync(none);
        if (active.Count > 0)
        {
            await context.Set<PairedDevice>().Where(device => device.RevokedUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(device => device.RevokedUtc, revokedUtc), none);
        }

        var rows = active.Select(device => new DeviceEvent
            {
                Id = Guid.NewGuid(), OccurredUtc = revokedUtc, Kind = DeviceEventKind.RevokedWithSessions, DeviceId = device.Id, DeviceName = device.Name,
            })
            .Concat(Enumerable.Range(0, endedCodes).Select(_ => new DeviceEvent
            {
                Id = Guid.NewGuid(), OccurredUtc = revokedUtc, Kind = DeviceEventKind.CodeBurnt,
            }))
            .ToList();
        if (rows.Count == 0)
        {
            return;
        }

        context.Set<DeviceEvent>().AddRange(rows);
        try
        {
            await context.SaveChangesAsync(none);
        }
        finally
        {
            foreach (var row in rows)
            {
                context.Entry(row).State = EntityState.Detached;
            }
        }
    }

    /// <param name="context">The app's database context, inside the reset's transaction</param>
    /// <param name="pairingCodes">The open pairing codes, ended in the same step; null without the Devices area</param>
    internal static async Task DeleteAllAsync(DbContext context, IPairingCodeRevoker? pairingCodes)
    {
        pairingCodes?.EndAll();
        if (context.Model.FindEntityType(typeof(PairedDevice)) is not null)
        {
            await context.Set<PairedDevice>().ExecuteDeleteAsync(CancellationToken.None);
        }
    }
}
