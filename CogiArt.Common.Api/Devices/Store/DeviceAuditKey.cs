// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The key of the audit's address values, in <c>device_audit_key</c>: one row (<see cref="SingleId"/>), the 32 random bytes protected
/// by the app's Data Protection (<see cref="ProtectedKey"/>, never the plain key) and when it was made.
/// </summary>
public class DeviceAuditKey
{
    public const short SingleId = 1;

    public short Id { get; set; } = SingleId;

    public string ProtectedKey { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public override string ToString() => nameof(DeviceAuditKey);
}
