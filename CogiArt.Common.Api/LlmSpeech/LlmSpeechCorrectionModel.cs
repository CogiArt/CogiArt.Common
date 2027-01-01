// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// One correction call on a resolved model: a single plain request (no stream, the thinking off, no tools) with the request's
/// temperature and output limit. Where the provider masks, it does so itself with the whole request, so every term may go along here, and
/// an answer with a withheld code is not used. A failed call
/// answers no content; the provider's words never leave this class. The output tokens include the thinking tokens the provider reported.
/// </summary>
/// <param name="llm">The resolved model and its configured provider</param>
public sealed class LlmSpeechCorrectionModel(ConfiguredLlm llm) : ISpeechCorrectionModel
{
    public string ModelId => llm.ApiModelId;

    public SpeechCloudService? CloudService =>
        LlmLocalModelRule.IsLocal(llm.LocalCandidateBaseUrl, llm.ApiModelId)
            ? null
            : new SpeechCloudService(
                llm.ProviderName ?? llm.ApiModelId,
                KcDisplayHost.Of(llm.ProviderAddress));

    public bool MasksText => llm.IsMasked;

    public string Mask(string text) => text;

    public bool MayCarry(string term) => true;

    public bool HasLeftover(string answer) => llm.IsMasked && answer.Contains(LlmMaskDefaults.Withheld, StringComparison.Ordinal);

    public async Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken)
    {
        var response = await llm.Provider.ProcessAsync(
            new LLMProviderRequest
            {
                SystemPrompt = request.SystemText,
                Message = request.Message,
                ModelId = llm.ApiModelId,
                Temperature = request.Temperature,
                MaxTokens = request.MaxOutputTokens,
                ThinkingBudgetTokens = ThinkingBudgetConstants.Disabled,
                Stream = false,
            },
            cancellationToken);
        var inputTokens = response.Usage.InputTokens;
        var outputTokens = TokenCount.Sum(response.Usage.OutputTokens, response.ReasoningTokens);
        return response.Success
            ? new SpeechCorrectionAnswer(true, response.Content, response.OutputTruncated, response.ReasoningWithoutContent, inputTokens, outputTokens)
            : new SpeechCorrectionAnswer(false, null, false, false, inputTokens, outputTokens);
    }
}
