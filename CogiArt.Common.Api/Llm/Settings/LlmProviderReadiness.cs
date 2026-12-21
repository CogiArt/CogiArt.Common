// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// Decides whether a stored provider can be called: enabled, with an endpoint <see cref="LlmProviderEndpointRule"/> allows,
/// and with a key when it needs one. A model is usable when it is enabled and its provider is. Services pass the app's switch through
/// <see cref="LlmEndpointPolicy"/>; the forms without it apply the rule without the switch.
/// </summary>
public static class LlmProviderReadiness
{
    public static bool IsUsable(LlmModelSetting model, LlmProviderSetting provider) =>
        IsUsable(model, provider, allowKeyOverPlainHttp: false);

    public static bool IsUsable(LlmProviderSetting provider) => IsUsable(provider, allowKeyOverPlainHttp: false);

    /// <param name="model">The stored model</param>
    /// <param name="provider">The model's provider</param>
    /// <param name="allowKeyOverPlainHttp">True when the app allows a key over plain http to another machine</param>
    public static bool IsUsable(LlmModelSetting model, LlmProviderSetting provider, bool allowKeyOverPlainHttp) =>
        model.IsEnabled && IsUsable(provider, allowKeyOverPlainHttp);

    /// <param name="provider">The stored provider</param>
    /// <param name="allowKeyOverPlainHttp">True when the app allows a key over plain http to another machine</param>
    public static bool IsUsable(LlmProviderSetting provider, bool allowKeyOverPlainHttp)
    {
        var hasApiKey = !string.IsNullOrEmpty(provider.ProtectedApiKey);
        return provider.IsEnabled
            && LlmProviderEndpointRule.IsAllowed(provider.BaseUrl, provider.RequiresApiKey, hasApiKey, allowKeyOverPlainHttp)
            && (!provider.RequiresApiKey || hasApiKey);
    }
}