// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The audit key row in the app's database context. Adding is safe against a second instance adding at the same moment (the primary
/// key decides, the loser reads the winner's key).
/// </summary>
/// <param name="context">The app's database context of the current scope</param>
public sealed class DeviceAuditKeyRepository<TContext>(TContext context) : IDeviceAuditKeyRepository
    where TContext : DbContext
{
    private const string InsertSql =
        "INSERT INTO device_audit_key (id, protected_key, created_utc) VALUES ({0}, {1}, {2}) ON CONFLICT (id) DO NOTHING";

    public Task<string?> FindAsync() =>
        context.Set<DeviceAuditKey>().AsNoTracking().Where(key => key.Id == DeviceAuditKey.SingleId).Select(key => key.ProtectedKey)
            .FirstOrDefaultAsync(CancellationToken.None);

    public async Task<string> AddOrGetAsync(DeviceAuditKey key)
    {
        await context.Database.ExecuteSqlRawAsync(InsertSql, [key.Id, key.ProtectedKey, key.CreatedUtc], CancellationToken.None);
        return await FindAsync() ?? key.ProtectedKey;
    }

    public Task ReplaceAsync(DeviceAuditKey key) =>
        context.Set<DeviceAuditKey>().Where(stored => stored.Id == key.Id).ExecuteUpdateAsync(
            setters => setters.SetProperty(stored => stored.ProtectedKey, key.ProtectedKey).SetProperty(stored => stored.CreatedUtc, key.CreatedUtc),
            CancellationToken.None);
}
