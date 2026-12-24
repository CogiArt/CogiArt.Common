// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.LocalApps;

/// <summary>Another app on this computer that keeps a new setup from being opened.</summary>
/// <param name="ShownName">Its name; null when the folder of the states cannot be read</param>
/// <param name="HasOwner">True when it has a password; false when its state is not known</param>
internal sealed record LocalAppFinding(string? ShownName, bool HasOwner);
