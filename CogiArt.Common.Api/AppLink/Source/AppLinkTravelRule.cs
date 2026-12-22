// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// Decides what travels: providers that are switched on and usable (an allowed address, and a key when they need one) and whose address
/// means the same on another machine. The others that are usable but local are named as staying at the source. Order is fixed, so the
/// content tag changes only with the content.
/// </summary>
public static class AppLinkTravelRule
{
    public static AppLinkAiContent Select(SharedAiProviderSet set, bool allowKeyOverPlainHttp)
    {
        var usable = set.Providers
            .Where(provider => IsUsable(provider, allowKeyOverPlainHttp))
            .OrderBy(provider => provider.Priority)
            .ThenBy(provider => provider.ProviderId, StringComparer.Ordinal)
            .ToList();
        var travelling = usable.Where(provider => !AppLinkHostRule.IsLocalToItsMachine(provider.BaseUrl)).Select(Outgoing).ToList();
        return new AppLinkAiContent
        {
            Providers = travelling,
            DefaultModelId = travelling.SelectMany(provider => provider.Models).Any(model => model.ModelId == set.DefaultModelId)
                ? set.DefaultModelId
                : null,
            OnlyAtSource = usable.Where(provider => AppLinkHostRule.IsLocalToItsMachine(provider.BaseUrl))
                .Select(provider => provider.ProviderName)
                .ToList(),
        };
    }

    private static bool IsUsable(SharedAiProvider provider, bool allowKeyOverPlainHttp)
    {
        var hasKey = !string.IsNullOrEmpty(provider.ApiKey);
        return provider.IsEnabled
            && (!provider.RequiresApiKey || hasKey)
            && LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasKey, allowKeyOverPlainHttp);
    }

    private static SharedAiProvider Outgoing(SharedAiProvider provider) =>
        new()
        {
            ProviderId = provider.ProviderId,
            ProviderName = provider.ProviderName,
            ApiKey = provider.RequiresApiKey ? provider.ApiKey : null,
            BaseUrl = provider.BaseUrl,
            ApiVersion = provider.ApiVersion,
            RequiresApiKey = provider.RequiresApiKey,
            IsEnabled = true,
            Priority = provider.Priority,
            Models = provider.Models.OrderBy(model => model.ModelId, StringComparer.Ordinal).ToList(),
        };
}
