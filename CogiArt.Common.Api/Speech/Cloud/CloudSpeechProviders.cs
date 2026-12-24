// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Cloud;

/// <summary>
/// Which cloud recognition models can be used: those whose provider the app names as usable (<see cref="ICloudSpeechProviderSource"/>:
/// stored, switched on and holding its key). Nothing is sent to find out.
/// </summary>
/// <param name="source">The app's providers</param>
public sealed class CloudSpeechProviders(ICloudSpeechProviderSource source)
{
    /// <summary>The ids of the usable choices, in the order of <see cref="CloudSpeechModels.All"/>.</summary>
    public async Task<IReadOnlyList<string>> ListUsableAsync(CancellationToken cancellationToken)
    {
        var usable = await source.ListUsableProviderIdsAsync(cancellationToken);
        return [.. CloudSpeechModels.All.Where(model => usable.Contains(model.ProviderId)).Select(model => model.Id)];
    }

    public Task<bool> IsRestingAsync(CloudSpeechModel model, CancellationToken cancellationToken) =>
        source.IsRestingAsync(model.ProviderId, cancellationToken);

    /// <summary>True when the provider of a choice can be used.</summary>
    /// <param name="model">The chosen model</param>
    public async Task<bool> FindUsableAsync(CloudSpeechModel model, CancellationToken cancellationToken) =>
        (await source.ListUsableProviderIdsAsync(cancellationToken)).Contains(model.ProviderId);
}
