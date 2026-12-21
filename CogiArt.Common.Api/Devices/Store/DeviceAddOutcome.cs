// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// What adding a paired device came to: added; refused because the owner session that made the code has ended; refused because the
/// owner already has the most active devices.
/// </summary>
public enum DeviceAddOutcome
{
    Added = 0,
    SessionEnded = 1,
    TooManyDevices = 2,
}
