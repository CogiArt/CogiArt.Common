// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The stored key of the audit's address values (<see cref="DeviceAuditKey"/>).
/// </summary>
public interface IDeviceAuditKeyRepository
{
    /// <returns>The protected key, or null when none is stored yet</returns>
    Task<string?> FindAsync();

    /// <summary>Stores the key unless another one was stored meanwhile.</summary>
    /// <returns>The protected key that is stored now (this one, or the one that came first)</returns>
    Task<string> AddOrGetAsync(DeviceAuditKey key);

    /// <summary>Overwrites the stored key (the old one can no longer be opened).</summary>
    Task ReplaceAsync(DeviceAuditKey key);
}
