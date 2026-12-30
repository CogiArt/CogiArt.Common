// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>What setting the value did.</summary>
/// <param name="Stored">False, and nothing stored, when the value is none of the choices or a proof is needed first</param>
/// <param name="ShorterStartedToWait">A shorter value waits now that did not wait before</param>
/// <param name="ProofNeeded">The value is shorter than the one in force and the request carried no proof; nothing was stored</param>
/// <param name="Told">The notice about it was stored with the value; false in an app without the notices of the library</param>
public sealed record ConversationRetentionChange(
    bool Stored, bool ShorterStartedToWait = false, bool ProofNeeded = false, bool Told = false);
