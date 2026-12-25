// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cloud;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// The one place that knows where the local speech service is and which speech settings apply. The address is the configured one
/// (<see cref="KcSpeechOptions"/>, checked when the app starts), never one from the database or the owner. Without a stored row
/// the defaults apply: speech input with the local service on, answers read aloud when the service runs on this machine
/// (or is the internal speech service of the same server), the default
/// voice; so speech works on a fresh installation without the owner choosing anything. A stored row whose switch or voice is null
/// takes the same default for that field; the AI correction of the recognised text is on unless the owner switched it off, the local
/// cleanup is off unless the owner switched it on, and Parakeet recognises the speech unless the owner chose another model.
/// </summary>
/// <param name="options">The library options with the configured address of the local speech service</param>
public sealed class LocalSpeechTarget(IOptions<CogiArtCommonOptions> options)
{
    /// <summary>
    /// The normalised configured address, with a trailing slash.
    /// </summary>
    public string Address { get; } = options.Value.Speech.NormalizedLocalSttUrl
        ?? throw new InvalidOperationException(KcSpeechOptions.InvalidAddressMessage);

    /// <summary>
    /// False when the app runs without a local speech service (<see cref="KcSpeechOptions.LocalSttAvailable"/>). An app that only holds
    /// the settings offers the local models whatever it has itself: they are for the apps that recognise speech.
    /// </summary>
    public bool LocalAvailable { get; } = options.Value.Speech.LocalSttAvailable || options.Value.Speech.SettingsOnly;

    /// <param name="stored">The stored row; null when nothing is stored</param>
    public EffectiveSpeechSettings Resolve(SpeechSetting? stored)
    {
        var settings = Stored(stored);

        // Without a local service speech is on only with a cloud model the owner chose: none is ever taken by itself.
        return LocalAvailable || CloudSpeechModels.Find(settings.RecognitionModel) is not null
            ? settings
            : settings with { Engine = SpeechEngine.None };
    }

    private EffectiveSpeechSettings Stored(SpeechSetting? stored) =>
        stored is null
            ? new EffectiveSpeechSettings(SpeechEngine.LocalStt, IsOnThisMachine(), SpeechVoiceIds.Default)
            : new EffectiveSpeechSettings(
                stored.Engine, stored.SpokenReplies ?? IsOnThisMachine(), stored.ReplyVoice ?? SpeechVoiceIds.Default, stored.AiCorrection ?? true,
                stored.Cleanup ?? false, stored.RecognitionModel ?? SpeechModelIds.Recognition, stored.SpokenReplies is not null);

    private bool IsOnThisMachine()
    {
        if (!LocalAvailable)
        {
            return false;
        }


        var host = new Uri(Address).DnsSafeHost;
        return LocalMachineHostRule.IsThisMachine(host) || options.Value.Speech.IsInternalServiceHost(host);
    }
}
