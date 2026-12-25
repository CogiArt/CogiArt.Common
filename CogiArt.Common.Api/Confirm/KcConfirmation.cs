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
public sealed record KcConfirmation(string Title, string Text, string Version);
