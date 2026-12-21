// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The paired devices and the device audit in the app's database context. Pairing locks <c>paired_device</c>, checks the owner session
/// that made the code and the owner's active count, and inserts the device and its audit row in one transaction; the revocation of all
/// devices with the owner's sessions takes the same lock, so a pairing never slips past it. The last use is written by a conditional
/// update (at most once per interval, never under a lock). The lookup reads by the unique hash index, active devices only.
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class PairedDeviceRepository<TContext>(TContext context) : IPairedDeviceRepository
    where TContext : DbContext
{
    public async Task<DeviceAddOutcome> AddAsync(PairedDevice device, Guid sessionId, int maxActive, DeviceExpiry expiry, DeviceEvent paired)
    {
        var none = CancellationToken.None;
        await using var transaction = await context.Database.BeginTransactionAsync(none);
        await context.Database.ExecuteSqlRawAsync(DevicesTables.LockSql, none);
        var now = device.CreatedUtc;
        if (!await context.Set<OwnerSession>().AsNoTracking().Where(OwnerSession.ActiveAt(now)).AnyAsync(session => session.Id == sessionId, none))
        {
            return DeviceAddOutcome.SessionEnded;
        }

        if (await CountActiveAsync(device.OwnerId, expiry, none) >= maxActive)
        {
            return DeviceAddOutcome.TooManyDevices;
        }

        paired.DeviceId = device.Id;
        paired.DeviceName = device.Name;
        context.Set<PairedDevice>().Add(device);
        context.Set<DeviceEvent>().Add(paired);
        try
        {
            await context.SaveChangesAsync(none);
            await transaction.CommitAsync(none);
        }
        finally
        {
            context.Entry(device).State = EntityState.Detached;
            context.Entry(paired).State = EntityState.Detached;
        }

        return DeviceAddOutcome.Added;
    }

    public Task<int> CountActiveAsync(int ownerId, DeviceExpiry expiry, CancellationToken cancellationToken) =>
        Devices().Where(PairedDevice.ActiveAt(expiry)).CountAsync(device => device.OwnerId == ownerId, cancellationToken);

    public Task<PairedDevice?> FindActiveByHashAsync(string tokenHash, DeviceExpiry expiry, CancellationToken cancellationToken) =>
        Devices().Where(PairedDevice.ActiveAt(expiry)).FirstOrDefaultAsync(device => device.TokenHash == tokenHash, cancellationToken);

    public Task TouchAsync(Guid id, DateTime usedUtc, string? ip, DateTime touchedBeforeUtc, CancellationToken cancellationToken) =>
        context.Set<PairedDevice>()
            .Where(device => device.Id == id && device.RevokedUtc == null && (device.LastUsedUtc == null || device.LastUsedUtc < touchedBeforeUtc))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(device => device.LastUsedUtc, usedUtc).SetProperty(device => device.LastSeenIp, ip),
                cancellationToken);

    public async Task<IReadOnlyList<PairedDevice>> ListAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
        await Devices().Where(device => device.OwnerId == ownerId)
            .OrderByDescending(device => device.CreatedUtc).ThenBy(device => device.Id).Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<bool> RenameAsync(int ownerId, Guid id, string? label, DeviceEvent renamed)
    {
        var none = CancellationToken.None;
        var device = await Devices().FirstOrDefaultAsync(stored => stored.Id == id && stored.OwnerId == ownerId && stored.RevokedUtc == null, none);
        if (device is null)
        {
            return false;
        }

        if (string.Equals(device.Label, label, StringComparison.Ordinal))
        {
            return true;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(none);
        var changed = await context.Set<PairedDevice>().Where(stored => stored.Id == id && stored.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(stored => stored.Label, label), none);
        if (changed == 0)
        {
            return false;
        }

        await AddEventAsync(renamed, device);
        await transaction.CommitAsync(none);
        return true;
    }

    public async Task<bool> RevokeAsync(int ownerId, Guid id, DateTime revokedUtc, DeviceEvent revoked)
    {
        var none = CancellationToken.None;
        var device = await Devices().FirstOrDefaultAsync(stored => stored.Id == id && stored.OwnerId == ownerId, none);
        if (device is null)
        {
            return false;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(none);
        var changed = await context.Set<PairedDevice>().Where(stored => stored.Id == id && stored.RevokedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(stored => stored.RevokedUtc, revokedUtc), none);
        if (changed == 1)
        {
            await AddEventAsync(revoked, device);
        }

        await transaction.CommitAsync(none);
        return true;
    }

    public async Task AddEventsAsync(IReadOnlyList<DeviceEvent> events)
    {
        context.Set<DeviceEvent>().AddRange(events);
        try
        {
            await context.SaveChangesAsync(CancellationToken.None);
        }
        finally
        {
            foreach (var row in events)
            {
                context.Entry(row).State = EntityState.Detached;
            }
        }
    }

    public async Task<IReadOnlyList<DeviceEvent>> ListEventsAsync(int skip, int take, CancellationToken cancellationToken) =>
        await context.Set<DeviceEvent>().AsNoTracking()
            .OrderByDescending(row => row.OccurredUtc).ThenBy(row => row.Id).Skip(skip).Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> DeleteEndedAsync(DateTime revokedBeforeUtc, DeviceExpiry expiredAt, CancellationToken cancellationToken)
    {
        var idle = expiredAt.IdleCutoffUtc;
        var lifetime = expiredAt.LifetimeCutoffUtc;
        return context.Set<PairedDevice>()
            .Where(device => (device.RevokedUtc != null && device.RevokedUtc < revokedBeforeUtc)
                || (device.LastUsedUtc ?? device.CreatedUtc) <= idle
                || device.CreatedUtc <= lifetime)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> DeleteEventsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        context.Set<DeviceEvent>().Where(row => row.OccurredUtc < cutoffUtc).ExecuteDeleteAsync(cancellationToken);

    private async Task AddEventAsync(DeviceEvent row, PairedDevice device)
    {
        row.DeviceId = device.Id;
        row.DeviceName = device.Name;
        await AddEventsAsync([row]);
    }

    private IQueryable<PairedDevice> Devices() => context.Set<PairedDevice>().AsNoTracking();
}
