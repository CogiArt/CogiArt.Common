// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The outcome of a disconnect on the linked side.</summary>
/// <param name="StillListedAtSource">True when the source could not be told: this app is still in its list of connected apps</param>
public sealed record AppLinkDisconnected(bool StillListedAtSource);
