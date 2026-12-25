// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// What the read-only part of the key ring check found (<see cref="KcKeyRingCheck.ReadStoredKeys"/>).
/// </summary>
/// <param name="Problems">What stops the start; empty when the key ring may be written to</param>
/// <param name="UnreadableRetiredKeys">Expired or revoked keys that cannot be read while enough others can; reason for a warning
/// only</param>
/// <param name="OnlyRetiredKeys">True when the ring holds keys and all of them have expired or been revoked</param>
internal sealed record KcStoredKeyRead(IReadOnlyList<string> Problems, int UnreadableRetiredKeys, bool OnlyRetiredKeys);
