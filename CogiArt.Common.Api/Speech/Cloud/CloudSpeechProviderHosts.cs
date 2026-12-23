// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// For an app with a single model setting (provider, base URL, key): which cloud speech provider of <see cref="CloudSpeechModels"/> a
/// base URL belongs to, by its exact host (case ignored), never by a part of it. The app's <see cref="ICloudSpeechProviderSource"/> can
/// name that provider as usable and hand over its own client for it; the key stays in the app. Nothing is sent.
/// </summary>
public static class CloudSpeechProviderHosts
{
    /// <summary>The hosts of the providers and their ids.</summary>
    public static IReadOnlyDictionary<string, string> Hosts { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["api.openai.com"] = CloudSpeechModels.OpenAiProviderId,
        ["api.mistral.ai"] = CloudSpeechModels.MistralProviderId,
        ["api.groq.com"] = CloudSpeechModels.GroqProviderId,
    };

    /// <summary>The provider id of the host of an absolute address; null for any other host or no absolute address.</summary>
    /// <param name="baseUrl">The base URL of the app's model setting</param>
    public static string? ProviderIdFor(string? baseUrl) =>
        Uri.TryCreate(baseUrl, UriKind.Absolute, out var address) && WebScheme.Is(address) && Hosts.TryGetValue(address.Host, out var providerId)
            ? providerId
            : null;
}
