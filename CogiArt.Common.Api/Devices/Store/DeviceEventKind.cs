// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// What a row of the device audit (<c>device_event</c>) records: a device paired, renamed by the owner, revoked by the owner, revoked by
/// itself, revoked together with the owner's other sessions (password change, authenticator change), and a waiting pairing code burnt
/// by wrong tries or by a password or authenticator change, a pairing code created and a pairing code cancelled by the owner. Stored as a
/// small integer: never renumber.
/// </summary>
public enum DeviceEventKind : short
{
    Paired = 0,
    Renamed = 1,
    Revoked = 2,
    SelfRevoked = 3,
    RevokedWithSessions = 4,
    CodeBurnt = 5,
    CodeCreated = 6,
    CodeCancelled = 7,
}
