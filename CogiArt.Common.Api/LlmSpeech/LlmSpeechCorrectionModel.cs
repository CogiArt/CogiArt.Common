// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// One correction call on a resolved model: a single plain request (no stream, the thinking off, no tools) with the request's
/// temperature and output limit. Nothing is masked, so every term may go along and no answer holds a trace of masking. A failed call
/// answers no content; the provider's words never leave this class. The output tokens include the thinking tokens the provider reported.
/// </summary>
/// <param name="llm">The resolved model and its configured provider</param>
public sealed class LlmSpeechCorrectionModel(ConfiguredLlm llm) : ISpeechCorrectionModel
{
    public string ModelId => llm.ApiModelId;

    public SpeechCloudService? CloudService =>
        AppLinkLocalModelRule.IsLocal(llm.LocalCandidateBaseUrl)
            ? null
            : new SpeechCloudService(
                llm.ProviderName ?? llm.ApiModelId,
                Uri.TryCreate(llm.ProviderAddress, UriKind.Absolute, out var address) ? address.Authority : string.Empty);

    public bool MasksText => false;

    public string Mask(string text) => text;

    public bool MayCarry(string term) => true;

    public bool HasLeftover(string answer) => false;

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
