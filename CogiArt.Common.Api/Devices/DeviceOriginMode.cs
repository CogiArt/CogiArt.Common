// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// How the pairing route and the device routes treat a browser <c>Origin</c> header: <see cref="RefuseAny"/> refuses every request that
/// carries one (a desktop client's native HTTP stack sends none); <see cref="AllowList"/> lets listed origins through
/// (<see cref="KcDevicesOptions.AllowedOrigins"/>, e.g. a browser extension) and binds a device to the origin it paired from.
/// </summary>
public enum DeviceOriginMode
{
    RefuseAny = 0,
    AllowList = 1,
}
