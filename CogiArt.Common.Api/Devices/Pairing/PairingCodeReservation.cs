// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// The answer of the code store to one try: the reserved code when the try was right, the owners whose waiting code this try burnt, or
/// the wait when the try came too soon after a wrong one (then nothing was compared or counted).
/// </summary>
/// <param name="Code">The reserved code, or null for a wrong, used, expired or burnt code</param>
/// <param name="Burnt">The owners whose code reached the wrong-try limit with this try</param>
/// <param name="RetryAfter">How long the client waits when the try was refused by the global failure interval; else null</param>
public sealed record PairingCodeReservation(PendingPairingCode? Code, IReadOnlyList<int> Burnt, TimeSpan? RetryAfter = null);
