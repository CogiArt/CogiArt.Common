// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Store;

/// <summary>
/// The state of a paired device as the owner sees it: active, expired (unused too long, or older than the lifetime limit) or revoked.
/// </summary>
public enum DeviceState
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
}
