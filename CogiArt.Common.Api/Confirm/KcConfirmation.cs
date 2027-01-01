// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// One thing to confirm, in the language of the owner. Title and text are plain text, never markup.
/// </summary>
/// <param name="Title">The question in one line</param>
/// <param name="Text">Everything the owner has to know before a yes</param>
/// <param name="Version">Stands for the whole content the yes sets off, also for what the text shortens or leaves out: for a tool call the
/// tool and all its arguments, for a draft the SHA-256 of the draft with its recipients, for a search its words. A counter or a time
/// alone is not enough. Stays in the app</param>
/// <param name="Details">What is technical, such as a tool and its arguments: shown in a field of its own under «Details», so that nothing
/// in the text can pass for it. Null where there is nothing</param>
/// <param name="DetailsOpen">The details are open from the start: for a content the text alone does not tell</param>
public sealed record KcConfirmation(string Title, string Text, string Version, string? Details = null, bool DetailsOpen = false);
