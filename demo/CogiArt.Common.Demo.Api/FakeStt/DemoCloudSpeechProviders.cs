// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The demo's stand-in for an app's cloud providers, active only when <c>Demo:Speech:FakeCloudProvider</c> names a provider id
/// (for example <c>groq</c>): that one provider counts as usable and its client points at the transcription route of the demo's
/// fake speech service (<c>Demo:Speech:FakeCloudUrl</c>, default this host's <c>/fake-stt/v1/</c>), so a cloud model can be shown
/// without any key and without any outside call. Without the setting no provider is usable, as in the library's default.
/// </summary>
/// <param name="configuration">Holds the provider id and the address</param>
/// <param name="httpClientFactory">Creates the client the library disposes</param>
public sealed class DemoCloudSpeechProviders(IConfiguration configuration, IHttpClientFactory httpClientFactory) : ICloudSpeechProviderSource
{
    public const string HttpClientName = "demo-fake-cloud";
    public const string DefaultUrl = "http://127.0.0.1:5180/fake-stt/v1/";

    public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(ProviderId() is { } id
            ? new HashSet<string>([id], StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal));

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
    {
        if (!string.Equals(ProviderId(), providerId, StringComparison.Ordinal))
        {
            return Task.FromResult<HttpClient?>(null);
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        client.BaseAddress = new Uri(configuration[DemoSettings.FakeCloudUrlKey] is { Length: > 0 } url ? url : DefaultUrl);
        return Task.FromResult<HttpClient?>(client);
    }

    private string? ProviderId() =>
        configuration[DemoSettings.FakeCloudProviderKey]?.Trim().ToLowerInvariant() is { Length: > 0 } id ? id : null;
}
