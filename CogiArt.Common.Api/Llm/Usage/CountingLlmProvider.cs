// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Sync;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Llm.Usage;

/// <summary>
/// Counts the calls of the client it wraps and hands every member on to it. A call is counted once when it ends, also when it failed
/// or was cancelled; the caller gets the answer or the exception unchanged. A stream and a model test report no usage here and count
/// as estimates (a model test of an HTTP client calls the model inside the wrapped client, so it is counted here). Every member of
/// <see cref="ILLMProvider"/> must be implemented here, also those with a default body.
/// </summary>
/// <param name="inner">The configured client of the provider</param>
/// <param name="recorder">Takes the numbers of a finished call</param>
/// <param name="time">Gives the calendar date in the app's time zone</param>
/// <param name="logger">Receives the type of a failure to count, which never reaches the caller</param>
internal sealed class CountingLlmProvider(ILLMProvider inner, ILlmCallRecorder recorder, TimeProvider time, ILogger logger) : ILLMProvider
{
    public string ProviderId => inner.ProviderId;

    public string ProviderName => inner.ProviderName;

    public bool IsEnabled => inner.IsEnabled;

    public bool SupportsStreaming => inner.SupportsStreaming;

    public bool SupportsToolChoice => inner.SupportsToolChoice;

    public ForcedToolChoiceSupport ResolveForcedToolChoiceSupport(LLMProviderRequest request) =>
        inner.ResolveForcedToolChoiceSupport(request);

    public void Configure(LLMProvider providerConfig) => inner.Configure(providerConfig);

    public Task<bool> ValidateApiKeyAsync(string apiKey) => inner.ValidateApiKeyAsync(apiKey);

    public int GetEffectiveInputTokenLimit(LLMModel model) => inner.GetEffectiveInputTokenLimit(model);

    public Task<List<LLMModelDiscovery>?> GetAvailableModelsAsync() => inner.GetAvailableModelsAsync();

    public async Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default)
    {
        var day = Today();
        LLMProviderResponse? response = null;
        try
        {
            response = await inner.ProcessAsync(request, cancellationToken);
            return response;
        }
        finally
        {
            await NoteAsync(() => LlmCallMeasure.Of(day, request, response));
        }
    }

    // Not an iterator itself, so a client that cannot stream still refuses at the call and nothing is counted.
    public IAsyncEnumerable<string> ProcessStreamAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        CountAsync(Today(), request, inner.ProcessStreamAsync(request, cancellationToken), cancellationToken);

    public async Task<LLMModelTestResult> TestModelAsync(string apiModelId, string? supportedParameters = null)
    {
        var day = Today();
        LLMModelTestResult? result = null;
        try
        {
            result = await inner.TestModelAsync(apiModelId, supportedParameters);
            return result;
        }
        finally
        {
            await NoteAsync(() => new LlmCallRecord(
                day,
                LlmModelSyncLimits.EstimatedTestInputTokens,
                LlmModelSyncLimits.TestMaxOutputTokens,
                result is not { Passed: true },
                true));
        }
    }

    private async IAsyncEnumerable<string> CountAsync(
        DateOnly day,
        LLMProviderRequest request,
        IAsyncEnumerable<string> tokens,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var answerChars = 0;
        var completed = false;
        try
        {
            await foreach (var token in tokens.WithCancellation(cancellationToken))
            {
                answerChars += token.Length;
                yield return token;
            }

            completed = true;
        }
        finally
        {
            await NoteAsync(() => LlmCallMeasure.Estimated(day, request, answerChars, !completed));
        }
    }

    private async Task NoteAsync(Func<LlmCallRecord> measure)
    {
        try
        {
            await recorder.RecordAsync(measure());
        }
        catch (Exception exception)
        {
            logger.LogWarning("A model call was not counted ({ExceptionType})", exception.GetType().Name);
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
