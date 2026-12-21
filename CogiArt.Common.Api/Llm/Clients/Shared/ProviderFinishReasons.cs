// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The finish and stop reasons with which a provider reports that the output-token limit ended the answer, so the content may be cut
/// off: "length" on the OpenAI-compatible APIs (finish_reason) and "max_tokens" on the Anthropic API (stop_reason). A stop by a
/// content filter ("content_filter") is not a cut at the limit and is not reported here; a caller that needs a whole answer checks the
/// text itself (the start greeting requires a sentence end).
/// </summary>

namespace CogiArt.Common.Api.Llm.Clients.Shared;

public static class ProviderFinishReasons
{
    public const string OpenAiLength = "length";
    public const string AnthropicMaxTokens = "max_tokens";

    public static bool IsOpenAiTruncation(string? reason) => string.Equals(reason, OpenAiLength, StringComparison.Ordinal);

    public static bool IsAnthropicTruncation(string? reason) => string.Equals(reason, AnthropicMaxTokens, StringComparison.Ordinal);
}
