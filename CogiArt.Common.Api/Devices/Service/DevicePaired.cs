// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The answer of a successful pairing, shown to the client once. The string form names the type only, so the token never reaches a log.
/// </summary>
/// <param name="DeviceId">The new device</param>
/// <param name="Token">The device token in plain text; only its hash is stored</param>
/// <param name="Scope">The scope the device holds</param>
/// <param name="ServerOrigin">The origin the client must compare with the one it confirmed</param>
public sealed record DevicePaired(Guid DeviceId, string Token, string Scope, string ServerOrigin)
{
    public override string ToString() => nameof(DevicePaired);
}
