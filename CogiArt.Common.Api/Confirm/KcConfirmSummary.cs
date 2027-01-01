// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// What the confirmation page shows.
/// </summary>
/// <param name="Title">The question</param>
/// <param name="Text">What the owner has to know, plain text</param>
/// <param name="Tag">Goes back with the yes and stands for exactly this title, text, version and details</param>
/// <param name="Details">What is technical, plain text, or null</param>
/// <param name="DetailsOpen">The details are open from the start</param>
public sealed record KcConfirmSummary(string Title, string Text, string Tag, string? Details, bool DetailsOpen);
