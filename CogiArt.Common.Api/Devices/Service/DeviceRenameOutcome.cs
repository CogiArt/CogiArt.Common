// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// What renaming a device came to: renamed, refused for the label, or no such device (or revoked).
/// </summary>
public enum DeviceRenameOutcome
{
    Renamed = 0,
    InvalidLabel = 1,
    NotFound = 2,
}
