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

    /// <summary>Runs after each client, for an address that moves between two looks at it.</summary>
    internal Action? ClientCreated { get; set; }

    /// <summary>Runs before the usable ids are answered, for something that happens while a change is being decided.</summary>
    internal Func<Task>? UsableListed { get; set; }

    public async Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken)
    {
        await (UsableListed?.Invoke() ?? Task.CompletedTask);
        return usable.ToHashSet(StringComparer.Ordinal);
    }

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken)
    {
        if (Handler is null || !usable.Contains(providerId, StringComparer.Ordinal))
        {
            return Task.FromResult<HttpClient?>(null);
        }

        ClientsCreated++;
        var client = new HttpClient(Handler, disposeHandler: false) { BaseAddress = new Uri(Address) };
        ClientCreated?.Invoke();
        return Task.FromResult<HttpClient?>(client);
    }
}
