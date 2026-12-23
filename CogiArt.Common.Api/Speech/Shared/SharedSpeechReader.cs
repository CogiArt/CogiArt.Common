// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>
/// The speech settings a linked app takes from its source, and whether this device can follow them: a local model needs a local
/// speech service here, and nothing else is used in its place.
/// </summary>
/// <param name="content">The shared content the app holds</param>
/// <param name="target">Knows whether there is a local speech service</param>
public sealed class SharedSpeechReader(IAppLinkSharedContent content, LocalSpeechTarget target)
{
    /// <returns>Null while the app's own settings apply</returns>
    public async Task<SharedSpeechSettings?> ReadAsync(CancellationToken cancellationToken) =>
        Parse(await content.ReadAsync(AppLinkProtocol.SpeechSection, cancellationToken));

    public bool LocalServiceMissing(SharedSpeechSettings shared) =>
        !target.LocalAvailable && shared.Engine == SpeechEngine.LocalStt && CloudSpeechModels.Find(shared.RecognitionModel) is null;

    /// <returns>Null when the content is not acceptable speech settings</returns>
    public static SharedSpeechSettings? Parse(byte[]? bytes)
    {
        if (bytes is null)
        {
            return null;
        }

        try
        {
            var shared = JsonSerializer.Deserialize<SharedSpeechSettings>(bytes, AppLinkJson.Options);
            return shared is not null
                && Enum.IsDefined(shared.Engine)
                && shared.ReplyVoice is not null && SpeechVoiceIds.All.Contains(shared.ReplyVoice, StringComparer.Ordinal)
                && shared.RecognitionModel is not null && IsKnownModel(shared.RecognitionModel)
                && shared.PauseMs is null or (>= SpeechFieldLimits.MinPauseMs and <= SpeechFieldLimits.MaxPauseMs)
                    ? shared
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsKnownModel(string model) =>
        CloudSpeechModels.Find(model) is not null || SpeechModelIds.RecognitionChoices.Contains(model, StringComparer.Ordinal);
}
