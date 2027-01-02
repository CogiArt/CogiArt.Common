// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Replaces personal values in every text of a request before the client it wraps sends it, and puts them back into the answer and into
/// the arguments of its tool calls. The request of the caller is never changed. An argument with a code nobody gave out marks the call as
/// <see cref="LLMFunctionCall.IsRejectedUnknownPseudonym"/>, and the app must not run it. A request with an image or without known
/// values is answered as failed and never sent, and there is no stream. Every member of <see cref="ILLMProvider"/> must be implemented
/// here, also those with a default body.
/// </summary>
/// <param name="inner">The client of the provider, counting included</param>
/// <param name="source">Gives the app's own values at every call</param>
/// <param name="house">Gives what the house hands out only for replacing; null when the app does not take it</param>
internal sealed class MaskingLlmProvider(ILLMProvider inner, ILlmMaskValueSource source, IHouseMaskValues? house = null) : ILLMProvider
{
    private const string ParagraphBreak = "\n\n";

    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string ProviderId => inner.ProviderId;

    public string ProviderName => inner.ProviderName;

    public bool IsEnabled => inner.IsEnabled;

    public bool SupportsStreaming => false;

    public bool SupportsToolChoice => inner.SupportsToolChoice;

    public ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) => inner.ResolveForcedToolChoiceSupport(request);

    public void Configure(LLMProvider providerConfig) => inner.Configure(providerConfig);

    public Task<bool> ValidateApiKeyAsync(string apiKey) => inner.ValidateApiKeyAsync(apiKey);

    public int GetEffectiveInputTokenLimit(LLMModel model) => inner.GetEffectiveInputTokenLimit(model);

    public Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync() => inner.GetAvailableModelsAsync();

    public Task<LLMModelTestResult> TestModelAsync(string apiModelId, string? supportedParameters = null) =>
        inner.TestModelAsync(apiModelId, supportedParameters);

    public IAsyncEnumerable<string> ProcessStreamAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(LlmMaskDefaults.NoStreamError);

    public async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ImagePng is not null)
        {
            return Refused(LlmMaskDefaults.ImageRefusedError);
        }

        var given = house is null ? [] : await house.ReadAsync(cancellationToken);
        if (given is null || await source.ReadAsync(cancellationToken) is not { } own)
        {
            return Refused(LlmMaskDefaults.ValuesUnknownError);
        }

        var mask = new LlmMask([.. own, .. given]);
        var masked = Masked(request, mask, out var inMessage);
        var response = await inner.ProcessAsync(masked, cancellationToken);
        response.Content = mask.Restore(response.Content, out var unknown);
        response.UnknownPseudonyms = unknown;
        response.MaskedInMessage = inMessage;
        foreach (var call in response.FunctionCalls)
        {
            Restore(call, mask);
        }

        return response;
    }

    private static LLMProviderResponse Refused(string error) => new() { Success = false, Error = error, ValuesUnknown = error == LlmMaskDefaults.ValuesUnknownError };

    // In the order the provider's cache reads a request, so a new value at its end never renumbers its start.
    private static LLMProviderRequest Masked(LLMProviderRequest request, LlmMask mask, out int inMessage)
    {
        var masked = request.Copy();
        masked.AvailableFunctions = request.AvailableFunctions.Select(tool => new LLMFunction
        {
            Name = tool.Name,
            Description = mask.Mask(tool.Description),
            Parameters = tool.Parameters.ToDictionary(parameter => parameter.Key, parameter => LlmMaskSchema.Masked(parameter.Value, mask.Mask)),
            RequiredParameters = tool.RequiredParameters,
        }).ToList();
        masked.SystemPrompt = mask.Mask(request.SystemPrompt);
        var before = mask.Replacements;
        masked.ConversationHistory = request.ConversationHistory
            .Select(message => new LLMMessage { Role = message.Role, Content = mask.Mask(message.Content), Timestamp = message.Timestamp })
            .ToList();
        masked.Message = mask.Mask(request.Message);
        inMessage = mask.Replacements - before;
        masked.VolatileSystemPrompt = request.VolatileSystemPrompt is { } text ? mask.Mask(text) : null;
        if (mask.Replacements > 0)
        {
            masked.SystemPrompt = masked.SystemPrompt.Length == 0
                ? LlmMaskDefaults.Explanation
                : masked.SystemPrompt + ParagraphBreak + LlmMaskDefaults.Explanation;
        }

        return masked;
    }

    private static void Restore(LLMFunctionCall call, LlmMask mask)
    {
        foreach (var (name, value) in call.Parameters.ToList())
        {
            var text = value as string;
            var written = text ?? JsonSerializer.Serialize(value, Readable);
            var restored = mask.Restore(written, out var unknown);
            call.IsRejectedUnknownPseudonym |= unknown > 0;
            if (!string.Equals(restored, written, StringComparison.Ordinal))
            {
                call.Parameters[name] = text is not null ? restored : JsonSerializer.Deserialize<JsonElement>(restored);
            }
        }
    }
}
