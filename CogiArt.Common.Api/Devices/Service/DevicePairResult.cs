// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The result of a pairing call.
/// </summary>
/// <param name="Outcome">What it came to</param>
/// <param name="Paired">The new device and its token, only when paired</param>
/// <param name="RetryAfter">How long the address must wait, only when throttled</param>
public sealed record DevicePairResult(DevicePairOutcome Outcome, DevicePaired? Paired = null, TimeSpan? RetryAfter = null);
