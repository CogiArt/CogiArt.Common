// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// How the address of an audit row compares with the device's last address: the same, or another one. The value itself is never sent.
/// </summary>
public enum DeviceEventAddress
{
    Same = 0,
    Other = 1,
}
