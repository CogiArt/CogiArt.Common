// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// One token of a text as the cleanup guard compares it.
/// </summary>
/// <param name="Key">A word in lower case, or a number as '#' and its value ("#42.5", "#-5"; "#?50,000" for a value that is ambiguous)</param>
/// <param name="Text">The text the token was read from</param>
/// <param name="Kind">Word, number, or a word of a time idiom ("halb" before a number)</param>
public readonly record struct CleanupToken(string Key, string Text, CleanupTokenKind Kind);
