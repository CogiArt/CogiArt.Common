// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Devices.Pairing;

/// <summary>
/// The answer of the code store to one try: the reserved code when the try was right, and the owners whose waiting code this try burnt.
/// </summary>
/// <param name="Code">The reserved code, or null for a wrong, used, expired or burnt code</param>
/// <param name="Burnt">The owners whose code reached the wrong-try limit with this try</param>
public sealed record PairingCodeReservation(PendingPairingCode? Code, IReadOnlyList<int> Burnt);
