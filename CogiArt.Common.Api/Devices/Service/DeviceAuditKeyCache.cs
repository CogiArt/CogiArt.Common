// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The opened audit key for the life of the process (a singleton), so the database and Data Protection are asked once; the gate lets
/// one caller load it.
/// </summary>
public sealed class DeviceAuditKeyCache
{
    public SemaphoreSlim Gate { get; } = new(1, 1);

    public byte[]? Key { get; set; }

    public override string ToString() => nameof(DeviceAuditKeyCache);
}
