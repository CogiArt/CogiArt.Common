// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// What asking for a pairing code came to: created, or refused for the label, the scope or the number of active devices.
/// </summary>
public enum DeviceCodeOutcome
{
    Created = 0,
    InvalidLabel = 1,
    InvalidScope = 2,
    TooManyDevices = 3,
}
