// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// The endpoint rule and the readiness with the app's switch <c>Llm.AllowKeyOverPlainHttp</c> applied; every service of the LLM area
/// asks this singleton, so the switch is read in one place. The switch is read once, when the policy is created.
/// </summary>
/// <param name="options">The library options; <c>Llm.AllowKeyOverPlainHttp</c> is the switch</param>
public sealed class LlmEndpointPolicy(IOptions<CogiArtCommonOptions> options)
{
    private readonly bool _allowKeyOverPlainHttp = options.Value.Llm.AllowKeyOverPlainHttp;

    public bool AllowKeyOverPlainHttp => _allowKeyOverPlainHttp;

    /// <param name="baseUrl">The endpoint the provider would be called at</param>
    /// <param name="requiresApiKey">Whether the provider needs a key to work</param>
    /// <param name="hasApiKey">Whether a key is stored, or is being stored in the same change</param>
    public bool IsAllowed(string? baseUrl, bool requiresApiKey, bool hasApiKey) =>
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey, hasApiKey, _allowKeyOverPlainHttp);

    /// <param name="baseUrl">The endpoint as sent</param>
    /// <param name="requiresApiKey">Whether the provider will need a key</param>
    /// <param name="hasApiKey">Whether the provider will hold a key after the change</param>
    /// <returns>The normalised endpoint, or null when it is refused</returns>
    public string? NormalizeBaseUrl(string? baseUrl, bool requiresApiKey, bool hasApiKey) =>
        ProviderBaseUrlRule.Normalize(baseUrl, requiresApiKey, hasApiKey, _allowKeyOverPlainHttp);

    public bool IsUsable(LlmModelSetting model, LlmProviderSetting provider) =>
        LlmProviderReadiness.IsUsable(model, provider, _allowKeyOverPlainHttp);

    public bool IsUsable(LlmProviderSetting provider) => LlmProviderReadiness.IsUsable(provider, _allowKeyOverPlainHttp);
}