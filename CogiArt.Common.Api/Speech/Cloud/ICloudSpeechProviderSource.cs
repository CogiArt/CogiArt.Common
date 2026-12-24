// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// The app's cloud providers for speech recognition. The key never passes through the library: the app hands over a client that is
/// ready to call the provider (its <see cref="HttpClient.BaseAddress"/> set to the provider's endpoint with a trailing slash, its
/// authorisation headers set), taken from the app's own guarded HTTP client, so the app keeps every rule about where a recording may
/// go. The default <see cref="NoCloudSpeechProviders"/> has none.
/// </summary>
public interface ICloudSpeechProviderSource
{
    /// <summary>The ids of the providers that are stored, switched on and hold a key (for example <c>openai</c>, <c>mistral</c>,
    /// <c>groq</c>).</summary>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken);

    /// <summary>A client ready to call the provider; null when its key is missing or cannot be read. The library disposes it.</summary>
    /// <param name="providerId">The provider of the chosen model</param>
    /// <param name="cancellationToken">Cancels the read</param>
    Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken);

    /// <summary>True while the provider is held back until the owner confirms its address.</summary>
    Task<bool> IsRestingAsync(string providerId, CancellationToken cancellationToken) => Task.FromResult(false);
}
