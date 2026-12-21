// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// A streaming provider double that plays one scripted attempt per call: every item is either a token that is yielded or an
/// exception that is thrown. When the attempts run out, the last one is played again.
/// </summary>
/// <param name="attempts">One list per call; each item is a string token or an exception</param>
internal sealed class ScriptedStreamProvider(params IReadOnlyList<object>[] attempts) : ILLMProvider
{
    internal int Calls { get; private set; }

    public string ProviderId => "scripted";

    public string ProviderName => "scripted";

    public bool IsEnabled => true;

    public bool SupportsStreaming => true;

    public void Configure(CogiArt.Common.Api.Llm.Providers.LLMProvider providerConfig)
    {
    }

    public Task<LLMProviderResponse> ProcessAsync(LLMProviderRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> ValidateApiKeyAsync(string apiKey) => Task.FromResult(true);

    public async IAsyncEnumerable<string> ProcessStreamAsync(
        LLMProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var attempt = attempts[Math.Min(Calls, attempts.Length - 1)];
        Calls++;
        await Task.Yield();

        foreach (var item in attempt)
        {
            if (item is Exception exception)
            {
                throw exception;
            }

            yield return (string)item;
        }
    }
}
