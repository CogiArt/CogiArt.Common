// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>Offers the speech settings that apply at this app to its linked apps.</summary>
/// <param name="repository">The app's settings</param>
/// <param name="target">The defaults of what was never chosen</param>
/// <param name="cloudProviders">Names the model that applies on this host</param>
public sealed class SpeechSectionSource(
    ISpeechSettingsRepository repository, LocalSpeechTarget target, CloudSpeechProviders cloudProviders) : IAppLinkSectionSource
{
    public string Section => AppLinkProtocol.SpeechSection;

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken)
    {
        var own = await repository.FindAsync(cancellationToken);
        var settings = target.Resolve(own);
        var model = await cloudProviders.EffectiveRecognitionModelAsync(
            settings.RecognitionModel, target.LocalAvailable, cancellationToken);
        return JsonSerializer.SerializeToUtf8Bytes(
            new SharedSpeechSettings(
                settings.Engine, settings.SpokenReplies, settings.ReplyVoice, settings.AiCorrection, settings.Cleanup,
                model, own?.SpeechPauseMs),
            AppLinkJson.Options);
    }
}
