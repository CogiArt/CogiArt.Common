// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Shared;

namespace CogiArt.Common.Api.Speech.Voice;

/// <summary>
/// The two narrow writes: the voice that reads the answers (called by an app's assistant skills, refused while the settings come
/// from a linked app) and the switch for spoken replies, which belongs to this app also while linked and has its own route. Each changes only its own column of a stored row; without one a row is stored with the engine of
/// <see cref="LocalSpeechTarget"/> and the one new value, the other left unset so its default keeps applying. Each returns the value
/// that applied before the change. A voice outside <see cref="SpeechVoiceIds.All"/> is refused with an exception and nothing is
/// written. The time of the change is the UTC system time.
/// </summary>
/// <param name="repository">Reads and writes the single speech settings row</param>
/// <param name="target">Supplies the defaults</param>
/// <param name="time">Names the time of the change</param>
/// <param name="shared">Tells whether the settings come from a linked app</param>
/// <param name="installTrigger">Asks for missing speech models after the switch changed</param>
public sealed class SpeechVoiceSettingsService(
    ISpeechSettingsRepository repository, LocalSpeechTarget target, TimeProvider time, SharedSpeechReader shared,
    SpeechModelInstallTrigger installTrigger)
{
    public const string VoiceNotOffered = "The voice is not one of the offered voices.";
    public const string ManagedElsewhere = "The speech settings are managed by the linked app.";

    /// <param name="replyVoice">One of <see cref="SpeechVoiceIds.All"/></param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>The voice that applied before the change</returns>
    public async Task<string> SetReplyVoiceAsync(string replyVoice, CancellationToken cancellationToken)
    {
        if (!SpeechVoiceIds.All.Contains(replyVoice, StringComparer.Ordinal))
        {
            throw new ArgumentException(VoiceNotOffered, nameof(replyVoice));
        }

        await RefuseSharedAsync(cancellationToken);

        var current = target.Resolve(await repository.FindAsync(cancellationToken));
        var now = time.GetUtcNow().UtcDateTime;
        if (!await repository.UpdateReplyVoiceAsync(replyVoice, now, cancellationToken))
        {
            await repository.SaveAsync(current.Engine, null, replyVoice, null, null, null, now, cancellationToken);
        }

        return current.ReplyVoice;
    }

    /// <param name="spokenReplies">Whether answers are read aloud by themselves</param>
    /// <param name="cancellationToken">Cancels the work</param>
    /// <returns>The switch that applied before the change</returns>
    public async Task<bool> SetSpokenRepliesAsync(bool spokenReplies, CancellationToken cancellationToken)
    {
        var current = target.Resolve(await repository.FindAsync(cancellationToken));
        var now = time.GetUtcNow().UtcDateTime;
        if (!await repository.UpdateSpokenRepliesAsync(spokenReplies, now, cancellationToken))
        {
            await repository.SaveAsync(target.Resolve(null).Engine, spokenReplies, null, null, null, null, now, cancellationToken);
        }

        installTrigger.Request();
        return current.SpokenReplies;
    }

    private async Task RefuseSharedAsync(CancellationToken cancellationToken)
    {
        if (await shared.ReadAsync(cancellationToken) is not null)
        {
            throw new InvalidOperationException(ManagedElsewhere);
        }
    }
}
