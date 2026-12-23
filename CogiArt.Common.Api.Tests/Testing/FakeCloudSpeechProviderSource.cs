// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// The app's cloud providers in a test: the usable ids the test names, and for each a client over the given handler (or none, as for
/// a key that cannot be read). Counts the clients handed out.
/// </summary>
/// <param name="usable">The ids of the usable providers</param>
internal sealed class FakeCloudSpeechProviderSource(params string[] usable) : ICloudSpeechProviderSource
{
    internal const string BaseAddress = "https://cloud.test/v1/";

    internal HttpMessageHandler? Handler { get; set; }

    internal string Address { get; set; } = BaseAddress;

    internal int ClientsCreated { get; private set; }

    public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(usable.ToHashSet(StringComparer.Ordinal));

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
    {
        if (Handler is null || !usable.Contains(providerId, StringComparer.Ordinal))
        {
            return Task.FromResult<HttpClient?>(null);
        }

        ClientsCreated++;
        return Task.FromResult<HttpClient?>(new HttpClient(Handler, disposeHandler: false) { BaseAddress = new Uri(Address) });
    }
}
