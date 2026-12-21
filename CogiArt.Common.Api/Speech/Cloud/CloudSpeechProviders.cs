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

    /// <summary>True when the provider of a choice can be used.</summary>
    /// <param name="model">The chosen model</param>
    public async Task<bool> FindUsableAsync(CloudSpeechModel model, CancellationToken cancellationToken) =>
        (await source.ListUsableProviderIdsAsync(cancellationToken)).Contains(model.ProviderId);

    /// <summary>
    /// The recognition model that applies. With a local speech service it is the chosen one. Without one
    /// (<see cref="KcSpeechOptions.LocalSttAvailable"/> off) a chosen cloud model stays, and a local or missing choice becomes the
    /// first usable cloud model, or the first cloud model when none is usable (whose key is then missing). Computed, never stored.
    /// </summary>
    /// <param name="chosen">The chosen model (stored, or the default)</param>
    /// <param name="localAvailable">False when the app runs without a local speech service</param>
    /// <param name="cancellationToken">Cancels the read</param>
    public async Task<string> EffectiveRecognitionModelAsync(string chosen, bool localAvailable, CancellationToken cancellationToken)
    {
        if (localAvailable || CloudSpeechModels.Find(chosen) is not null)
        {
            return chosen;
        }

        var usable = await ListUsableAsync(cancellationToken);
        return usable.Count > 0 ? usable[0] : CloudSpeechModels.All[0].Id;
    }
}
