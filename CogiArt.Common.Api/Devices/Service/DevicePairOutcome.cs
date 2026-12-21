// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// What a pairing call came to. Every failure of the code itself (wrong, used, expired, burnt, its session ended) is one
/// <see cref="CodeInvalid"/>.
/// </summary>
public enum DevicePairOutcome
{
    Paired = 0,
    InvalidName = 1,
    CodeInvalid = 2,
    OriginRefused = 3,
    TooManyDevices = 4,
    Throttled = 5,
    AddressUnknown = 6,
}
