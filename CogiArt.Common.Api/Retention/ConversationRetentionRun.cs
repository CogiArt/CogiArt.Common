// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>What one question brought.</summary>
/// <param name="Days">By how many days a deletion run may delete now; null: nothing</param>
/// <param name="Held">What to hold from now on; null keeps what is held</param>
/// <param name="NoHouse">There is no house: nothing shorter than the default is shown</param>
internal sealed record ConversationRetentionRun(int? Days, ConversationRetentionState? Held, bool NoHouse = false);
