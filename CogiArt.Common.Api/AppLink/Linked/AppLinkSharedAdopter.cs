// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Shared.Consent;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Copies the held shared sections into the app's own stores, for "adopt". An area the app does not have is skipped. Running it
/// again changes nothing more; own names of the same term stay.
/// </summary>
/// <param name="content">The shared content the app holds</param>
/// <param name="time">Dates the new rows</param>
/// <param name="speech">Reads the shared speech settings; null without the speech area</param>
/// <param name="speechSettings">The own speech settings; null without the speech area</param>
/// <param name="sharedNames">Reads the shared names; null without the speech area</param>
/// <param name="names">The own names; null without the speech area</param>
/// <param name="profiles">The own profile; null without the profile area</param>
public sealed class AppLinkSharedAdopter(
    IAppLinkSharedContent content,
    TimeProvider time,
    SharedSpeechReader? speech = null,
    ISpeechSettingsRepository? speechSettings = null,
    SharedGlossaryReader? sharedNames = null,
    ISpeechGlossaryRepository? names = null,
    IOwnerProfileStore? profiles = null,
    SharedSpeechConsentService? consent = null)
{
    public async Task CopyAsync(CancellationToken cancellationToken)
    {
        await CopySpeechAsync(cancellationToken);
        await CopyNamesAsync(cancellationToken);
        await CopyProfileAsync(cancellationToken);
    }

    private async Task CopySpeechAsync(CancellationToken cancellationToken)
    {
        if (speech is null || speechSettings is null || await speech.ReadAsync(cancellationToken) is not { } shared)
        {
            return;
        }

        // What applies here now stays: reading aloud is the device's own switch, and what still waits for consent is not taken.
        var effective = await speechSettings.FindAsync(cancellationToken);
        var model = effective?.RecognitionModel ?? shared.RecognitionModel;
        // A cloud model nobody agreed to does not become the own choice.
        if (CloudSpeechModels.Find(model) is not null && consent is not null
            && (await consent.VerdictAsync(cancellationToken))?.Agreed.Any(agreed => agreed.Kind == SpeechCloudKinds.Recognition) != true)
        {
            model = SpeechModelIds.Recognition;
        }

        await speechSettings.SaveAsync(
            effective?.Engine ?? shared.Engine, effective?.SpokenReplies ?? shared.SpokenReplies, shared.ReplyVoice,
            effective?.AiCorrection ?? shared.AiCorrection, shared.Cleanup, model,
            time.GetUtcNow().UtcDateTime, cancellationToken);
        if (shared.PauseMs is { } pause)
        {
            await speechSettings.UpdatePauseAsync(pause, cancellationToken);
        }
    }

    private async Task CopyNamesAsync(CancellationToken cancellationToken)
    {
        if (sharedNames is null || names is null)
        {
            return;
        }

        var own = await names.ListAsync(cancellationToken);
        var terms = own.Select(entry => entry.Term).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var room = SpeechGlossaryLimits.MaxOwnEntries - own.Count;
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var entry in (await sharedNames.ReadAsync(cancellationToken)).Where(entry => terms.Add(entry.Term)).Take(room))
        {
            await names.AddAsync(
                new SpeechGlossaryEntry
                {
                    Id = Guid.NewGuid(), Term = entry.Term, Mishearings = [.. entry.Mishearings], CreatedUtc = now, UpdatedUtc = now,
                },
                cancellationToken);
        }
    }

    private async Task CopyProfileAsync(CancellationToken cancellationToken)
    {
        if (profiles is null
            || ProfileSectionConsumer.Read(await content.ReadAsync(AppLinkProtocol.ProfileSection, cancellationToken)) is not { } profile)
        {
            return;
        }

        await profiles.SaveNameAsync(profile.Name, cancellationToken);
        if (profile.Picture is { } picture)
        {
            await profiles.SavePictureAsync(picture, cancellationToken);
        }
    }
}
