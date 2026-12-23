// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What "adopt" did.</summary>
/// <param name="Outcome">Whether it was done, else why not</param>
/// <param name="StillListedAtSource">True when the source could not be told: this app is still in its list of connected apps</param>
public sealed record AppLinkAdoption(AppLinkOutcome Outcome, bool StillListedAtSource = false);
