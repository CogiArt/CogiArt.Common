// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The source app's providers as a test sets them.</summary>
internal sealed class FakeSharedProviders : ISharedAiProviderReader
{
    internal bool Locked { get; set; }

    internal List<SharedAiProvider> Providers { get; } = [];

    internal string? DefaultModelId { get; set; }

    public Task<bool> IsLockedAsync(CancellationToken cancellationToken) => Task.FromResult(Locked);

    public Task<SharedAiProviderSet> ReadAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new SharedAiProviderSet { Providers = Providers.ToList(), DefaultModelId = DefaultModelId });

    internal static SharedAiProvider Provider(
        string id, string? key, string? baseUrl = null, bool requiresApiKey = true, bool isEnabled = true, params SharedAiModel[] models) =>
        new()
        {
            ProviderId = id,
            ProviderName = id + " name",
            ApiKey = key,
            BaseUrl = baseUrl ?? $"https://{id.ToLowerInvariant()}.example.com/v1/",
            ApiVersion = "v1",
            RequiresApiKey = requiresApiKey,
            IsEnabled = isEnabled,
            Priority = 1,
            Models = models,
        };

    internal static SharedAiModel Model(string id, bool isEnabled = true) =>
        new() { ModelId = id, ModelName = id + " name", ApiModelId = id + "-api", IsEnabled = isEnabled };
}
