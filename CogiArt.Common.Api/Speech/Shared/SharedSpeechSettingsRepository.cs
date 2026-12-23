// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared.Consent;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>
/// Lays the shared settings over the app's own row: whoever reads sees what applies, the own row stays as it was and applies again
/// after a disconnect. Writes go to the own row; the services refuse them while shared settings apply, except the switch for spoken replies: it is this
/// app's own, and the source's value applies only until it was set here.
/// </summary>
/// <param name="own">The app's own row</param>
/// <param name="shared">The settings taken from the source</param>
/// <param name="gate">Holds back what would send audio or text to a new cloud service</param>
public sealed class SharedSpeechSettingsRepository(
    ISpeechSettingsRepository own, SharedSpeechReader shared, SharedSpeechGate gate) : ISpeechSettingsRepository
{
    public async Task<SpeechSetting?> FindAsync(CancellationToken cancellationToken)
    {
        if (await shared.ReadAsync(cancellationToken) is not { } offered)
        {
            return await OwnAsync(cancellationToken);
        }

        var device = await own.FindAsync(cancellationToken);
        var settings = (await gate.ApplyAsync(offered, device, cancellationToken)).Applies;
        return new SpeechSetting
        {
            Id = SpeechFieldLimits.SingleRowId,
            Engine = shared.LocalServiceMissing(settings) ? SpeechEngine.None : settings.Engine,
            SpokenReplies = device?.SpokenReplies ?? settings.SpokenReplies,
            ReplyVoice = settings.ReplyVoice,
            AiCorrection = settings.AiCorrection,
            Cleanup = settings.Cleanup,
            RecognitionModel = settings.RecognitionModel,
            SpeechPauseMs = settings.PauseMs,
        };
    }

    public async Task SaveAsync(
        SpeechEngine engine, bool? spokenReplies, string? replyVoice, bool? aiCorrection, bool? cleanup, string? recognitionModel,
        DateTime updatedUtc, CancellationToken cancellationToken)
    {
        await own.SaveAsync(engine, spokenReplies, replyVoice, aiCorrection, cleanup, recognitionModel, updatedUtc, cancellationToken);
        if (recognitionModel is not null)
        {
            await gate.RememberAsync(recognitionModel, cancellationToken);
        }
    }

    // A background sync may move the chosen provider to another host: speech stays off until the owner agrees to it.
    private async Task<SpeechSetting?> OwnAsync(CancellationToken cancellationToken)
    {
        var stored = await own.FindAsync(cancellationToken);
        if (stored is null || (await gate.OwnAsync(stored, cancellationToken))?.Questions is not { Count: > 0 })
        {
            return stored;
        }

        return new SpeechSetting
        {
            Id = stored.Id,
            Engine = SpeechEngine.None,
            SpokenReplies = stored.SpokenReplies,
            ReplyVoice = stored.ReplyVoice,
            AiCorrection = stored.AiCorrection,
            Cleanup = stored.Cleanup,
            RecognitionModel = stored.RecognitionModel,
            SpeechPauseMs = stored.SpeechPauseMs,
            UpdatedUtc = stored.UpdatedUtc,
        };
    }

    public Task UpdatePauseAsync(int pauseMs, CancellationToken cancellationToken) => own.UpdatePauseAsync(pauseMs, cancellationToken);

    public Task<bool> UpdateSpokenRepliesAsync(bool spokenReplies, DateTime updatedUtc, CancellationToken cancellationToken) =>
        own.UpdateSpokenRepliesAsync(spokenReplies, updatedUtc, cancellationToken);

    public Task<bool> UpdateReplyVoiceAsync(string replyVoice, DateTime updatedUtc, CancellationToken cancellationToken) =>
        own.UpdateReplyVoiceAsync(replyVoice, updatedUtc, cancellationToken);
}
