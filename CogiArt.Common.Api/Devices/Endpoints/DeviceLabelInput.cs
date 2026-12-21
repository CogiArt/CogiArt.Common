// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Endpoints;

/// <summary>
/// The body of a rename.
/// </summary>
/// <param name="Label">The owner's new name for the device, or null/empty to clear it</param>
public sealed record DeviceLabelInput(string? Label);
