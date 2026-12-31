// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Sync;

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Turns one call into its numbers. The tokens are those the provider reported (cache tokens as input, reasoning tokens as output);
/// when it reported none, they are estimated from the length of the request and of the answer (<see cref="UsageEstimate"/>; an image
/// is not estimated).
/// </summary>
internal static class LlmCallMeasure
{
    internal static LlmCallRecord Of(DateOnly day, LLMProviderRequest request, LLMProviderResponse? response)
    {
        var failed = response is not { Success: true };
        if (response is not null)
        {
            var usage = response.Usage;
            var input = TokenCount.Sum(usage.InputTokens, usage.CacheCreationInputTokens, usage.CacheReadInputTokens);
            var output = TokenCount.Sum(usage.OutputTokens, response.ReasoningTokens);
            if (input > 0 || output > 0)
            {
                return new LlmCallRecord(day, input, output, failed, false);
            }
        }

        return Estimated(day, request, response is null ? 0 : AnswerChars(response), failed);
    }

    internal static LlmCallRecord Estimated(DateOnly day, LLMProviderRequest request, int answerChars, bool failed) =>
        new(day, UsageEstimate.Tokens(RequestChars(request)), UsageEstimate.Tokens(answerChars), failed, true);

    private static int RequestChars(LLMProviderRequest request) =>
        (request.EffectiveSystemPrompt?.Length ?? 0)
        + (request.Message?.Length ?? 0)
        + request.ConversationHistory.Sum(message => message.Content?.Length ?? 0)
        + request.AvailableFunctions.Sum(function =>
            (function.Name?.Length ?? 0) + (function.Description?.Length ?? 0) + JsonSerializer.Serialize(function.Parameters).Length);

    private static int AnswerChars(LLMProviderResponse response) =>
        (response.Content?.Length ?? 0)
        + response.FunctionCalls.Sum(call => call.FunctionName.Length + JsonSerializer.Serialize(call.Parameters).Length);
}
