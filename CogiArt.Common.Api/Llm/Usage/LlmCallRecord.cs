// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>One finished model call, in numbers only.</summary>
/// <param name="Day">The calendar date in the app's time zone when the call was made</param>
/// <param name="InputTokens">The input tokens, as reported or estimated</param>
/// <param name="OutputTokens">The output tokens, as reported or estimated</param>
/// <param name="Failed">True when the call failed, was cancelled or timed out</param>
/// <param name="Estimated">True when the tokens are an estimate</param>
public sealed record LlmCallRecord(DateOnly Day, long InputTokens, long OutputTokens, bool Failed, bool Estimated);
