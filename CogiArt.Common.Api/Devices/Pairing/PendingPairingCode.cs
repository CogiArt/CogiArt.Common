// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// A code reserved by a right try, handed to the pairing step: whose it is, the session that made it, the label and scope the owner
/// chose and when it stops working. The string form names the type only.
/// </summary>
/// <param name="OwnerId">The owner who made the code</param>
/// <param name="SessionId">The owner session that made it; the code dies with it</param>
/// <param name="Label">The owner's name for the device, or null</param>
/// <param name="Scope">The scope the device gets</param>
/// <param name="ExpiresUtc">When the code stops working</param>
public sealed record PendingPairingCode(int OwnerId, Guid SessionId, string? Label, string Scope, DateTime ExpiresUtc)
{
    public override string ToString() => nameof(PendingPairingCode);
}
