// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Usage;

/// <summary>
/// The app's daily token budget for model calls the library makes (the AI correction and the local cleanup of a recognised text). The
/// library asks before each call and reports the tokens of every call it made, whatever came of it. The default
/// <see cref="UnlimitedLlmUsageMeter"/> allows every call and records nothing.
/// </summary>
public interface ILlmUsageMeter
{
    /// <summary>True when a call of about <paramref name="estimatedTokens"/> tokens fits the budget and its usage can be recorded.</summary>
    /// <param name="estimatedTokens">The estimated input plus the most output tokens of the call</param>
    /// <param name="cancellationToken">Cancels the check</param>
    Task<bool> MayCallAsync(int estimatedTokens, CancellationToken cancellationToken);

    /// <summary>Records the tokens of a call that was made.</summary>
    /// <param name="inputTokens">The input tokens, as reported or estimated</param>
    /// <param name="outputTokens">The output tokens, as reported or estimated</param>
    Task RecordAsync(int inputTokens, int outputTokens);
}
