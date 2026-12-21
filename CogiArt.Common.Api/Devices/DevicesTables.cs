// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// The tables of the Devices area, their index and check names, and the lock statement that makes "count the owner's active devices,
/// then add one" a single step.
/// </summary>
public static class DevicesTables
{
    public const string PairedDevice = "paired_device";
    public const string DeviceEvent = "device_event";
    public const string DeviceAuditKey = "device_audit_key";
    public const string TokenHashIndex = "ux_paired_device_token_hash";
    public const string EventTimeIndex = "ix_device_event_occurred_utc";
    public const string OsCheckName = "ck_paired_device_os";
    public const string ArchCheckName = "ck_paired_device_arch";
    public const string ScopeCheckName = "ck_paired_device_scope";
    public const string ScopeCheck = "scope <> ''";
    public const string LockSql = "LOCK TABLE paired_device IN SHARE ROW EXCLUSIVE MODE";
}
