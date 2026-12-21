// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Usage;

/// <summary>
/// Estimates the token count of a text from its length, for providers that report no usage on a stream.
/// </summary>
public static class UsageEstimate
{
    public const int CharsPerTokenEstimate = 3;

    /// <param name="chars">Number of characters of the text</param>
    /// <returns>The estimated tokens, rounded up; 0 for no text</returns>
    public static int Tokens(int chars) =>
        chars <= 0 ? 0 : (chars + CharsPerTokenEstimate - 1) / CharsPerTokenEstimate;
}
