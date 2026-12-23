// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The source port over the library's own AI tables, for a source that keeps its providers there. It hands over every provider,
/// switched off or not. A stored key that cannot be opened throws: left out silently, the provider would lose its key in every
/// linked app.
/// </summary>
/// <param name="repository">The stored providers and models</param>
/// <param name="protector">Opens the stored keys</param>
/// <param name="options">Says whether the provider settings are locked</param>
public sealed class LlmSharedAiProviderReader(
    ILlmSettingsRepository repository, ISecretProtector protector, IOptions<CogiArtCommonOptions> options) : ISharedAiProviderReader
{
    public Task<bool> IsLockedAsync(CancellationToken cancellationToken) =>
        Task.FromResult(options.Value.Llm.ProviderSettingsLocked);

    public async Task<SharedAiProviderSet> ReadAsync(CancellationToken cancellationToken)
    {
        var providers = await repository.ListProvidersAsync(cancellationToken);
        var models = await repository.ListModelsAsync(cancellationToken);
        return new SharedAiProviderSet
        {
            Providers = providers.Select(provider => new SharedAiProvider
            {
                ProviderId = provider.ProviderId,
                ProviderName = provider.ProviderName,
                ApiKey = string.IsNullOrEmpty(provider.ProtectedApiKey) ? null : protector.Unprotect(provider.ProtectedApiKey),
                BaseUrl = provider.BaseUrl,
                ApiVersion = provider.ApiVersion,
                RequiresApiKey = provider.RequiresApiKey,
                IsEnabled = provider.IsEnabled,
                Priority = provider.Priority,
                Models = models
                    .Where(model => string.Equals(model.ProviderId, provider.ProviderId, StringComparison.OrdinalIgnoreCase))
                    .Select(model => new SharedAiModel
                    {
                        ModelId = model.ModelId,
                        ModelName = model.ModelName,
                        ApiModelId = model.ApiModelId,
                        IsEnabled = model.IsEnabled,
                    })
                    .ToList(),
            }).ToList(),
            DefaultModelId = models.FirstOrDefault(model => model.IsDefault)?.ModelId,
        };
    }
}
