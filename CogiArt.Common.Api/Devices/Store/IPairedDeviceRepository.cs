// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// Self-committing access to the paired devices and their audit rows. Writes after a successful check (pairing, rename, revocation, audit
/// rows) take no cancellation token. An event passed in carries kind, time and address hash; the repository fills in the device id and
/// name from the row it changes.
/// </summary>
public interface IPairedDeviceRepository
{
    /// <summary>
    /// Adds the device and its audit row in one transaction under a table lock, only while the owner session
    /// <paramref name="sessionId"/> is active and the owner has fewer than <paramref name="maxActive"/> active devices.
    /// </summary>
    Task<DeviceAddOutcome> AddAsync(PairedDevice device, Guid sessionId, int maxActive, DeviceExpiry expiry, DeviceEvent paired);

    /// <summary>How many active devices the owner has.</summary>
    Task<int> CountActiveAsync(int ownerId, DeviceExpiry expiry, CancellationToken cancellationToken);

    /// <summary>The active device with this token hash, or null.</summary>
    Task<PairedDevice?> FindActiveByHashAsync(string tokenHash, DeviceExpiry expiry, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the last use and the address of the use, only when the last use is unknown or before <paramref name="touchedBeforeUtc"/>.
    /// </summary>
    Task TouchAsync(Guid id, DateTime usedUtc, string? ip, DateTime touchedBeforeUtc, CancellationToken cancellationToken);

    /// <summary>The owner's devices, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<PairedDevice>> ListAsync(int ownerId, int limit, CancellationToken cancellationToken);

    /// <summary>Sets the owner's label of a device that is not revoked; writes the audit row when it changed.</summary>
    /// <returns>False when the owner has no such device or it is revoked</returns>
    Task<bool> RenameAsync(int ownerId, Guid id, string? label, DeviceEvent renamed);

    /// <summary>Revokes the device; writes the audit row only when this call revoked it.</summary>
    /// <returns>False when the owner has no such device</returns>
    Task<bool> RevokeAsync(int ownerId, Guid id, DateTime revokedUtc, DeviceEvent revoked);

    /// <summary>Adds audit rows that belong to no change of a device row (a burnt pairing code).</summary>
    Task AddEventsAsync(IReadOnlyList<DeviceEvent> events);

    /// <summary>The audit rows, newest first.</summary>
    Task<IReadOnlyList<DeviceEvent>> ListEventsAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>Deletes devices revoked before <paramref name="revokedBeforeUtc"/> or expired at <paramref name="expiredAt"/>.</summary>
    Task<int> DeleteEndedAsync(DateTime revokedBeforeUtc, DeviceExpiry expiredAt, CancellationToken cancellationToken);

    /// <summary>Deletes audit rows older than <paramref name="cutoffUtc"/>.</summary>
    Task<int> DeleteEventsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
