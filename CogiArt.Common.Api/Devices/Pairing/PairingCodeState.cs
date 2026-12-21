// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// Where the owner's pairing code stands, for the progress of the pairing dialog: none, waiting for the client, paired (a device was made
/// from it), burnt (too many wrong tries), expired; reserved only inside the store while a right try is being paired (shown as waiting).
/// </summary>
public enum PairingCodeState
{
    None = 0,
    Waiting = 1,
    Paired = 2,
    Burnt = 3,
    Expired = 4,
    Reserved = 5,
}
