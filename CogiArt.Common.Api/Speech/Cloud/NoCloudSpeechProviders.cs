// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// The default <see cref="ICloudSpeechProviderSource"/> of an app without cloud providers: no cloud model can be chosen and a stored
/// cloud choice answers that its key is missing.
/// </summary>
public sealed class NoCloudSpeechProviders : ICloudSpeechProviderSource
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>(StringComparer.Ordinal);

    public Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken cancellationToken) => Task.FromResult(None);

    public Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken cancellationToken) => Task.FromResult<HttpClient?>(null);
}
