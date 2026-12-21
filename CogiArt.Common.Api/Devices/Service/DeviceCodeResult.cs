// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The result of asking for a pairing code.
/// </summary>
/// <param name="Outcome">What it came to</param>
/// <param name="Created">The code, only when created</param>
public sealed record DeviceCodeResult(DeviceCodeOutcome Outcome, DeviceCodeCreated? Created = null);
