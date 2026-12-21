// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Model lists and test results per provider and model, set by the test; every test call passes with
/// <see cref="InputTokensPerTest"/> and <see cref="OutputTokensPerTest"/> unless a result is set for its model.
/// </summary>
internal sealed class FakeModelEndpointClient : ILlmModelEndpointClient
{
    internal const int InputTokensPerTest = 9;
    internal const int OutputTokensPerTest = 1;

    internal Dictionary<string, ModelList> Lists { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, ModelTestOutcome> Results { get; } = new(StringComparer.Ordinal);

    internal List<string> ListedProviders { get; } = [];

    internal List<string> TestedModels { get; } = [];

    internal Func<Task>? DuringTest { get; set; }

    internal static ModelList Listed(params string[] apiModelIds) =>
        new(ModelListOutcome.Listed, apiModelIds.Select(id => new DiscoveredModel(id, $"Name {id}")).ToList());

    internal static ModelTestOutcome Failed(ModelTestErrorKind kind) => new(false, kind, 30, InputTokensPerTest, 0);

    public Task<ModelList> ListModelsAsync(LlmProviderSetting provider, CancellationToken cancellationToken)
    {
        ListedProviders.Add(provider.ProviderId);
        return Task.FromResult(Lists.GetValueOrDefault(provider.ProviderId) ?? new ModelList(ModelListOutcome.Unreachable, []));
    }

    public async Task<ModelTestOutcome> TestModelAsync(LlmProviderSetting provider, string apiModelId, CancellationToken cancellationToken)
    {
        TestedModels.Add(apiModelId);
        if (DuringTest is not null)
        {
            await DuringTest();
        }

        return Results.GetValueOrDefault(apiModelId) ?? new ModelTestOutcome(true, null, 12, InputTokensPerTest, OutputTokensPerTest);
    }
}
