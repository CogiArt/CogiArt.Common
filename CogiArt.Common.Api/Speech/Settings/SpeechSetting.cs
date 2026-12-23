// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// The single row of <c>speech_setting</c>: the engine for speech input, whether answers are read aloud and the voice that reads them
/// (one of <see cref="SpeechVoiceIds.All"/>). No row means the defaults (<see cref="LocalSpeechTarget"/>); a null
/// <see cref="SpokenReplies"/> or <see cref="ReplyVoice"/> means "never chosen" and also takes the default, so saving the engine alone
/// never fixes a default as the owner's choice. A null <see cref="AiCorrection"/> means "never chosen" too and takes the default (on):
/// the recognised text of the assistant bar is then corrected by the owner's default model. A null <see cref="Cleanup"/> means "never
/// chosen" and takes the default (off): the local cleanup of dictated German text runs only when the owner switched it on. A null
/// <see cref="RecognitionModel"/> means "never chosen" and takes <see cref="SpeechModelIds.Recognition"/>. One row at most (<see cref="SpeechFieldLimits.SingleRowId"/>). The address of the speech
/// service is configured and the local service needs no key, so the row holds neither.
/// </summary>
public class SpeechSetting
{
    public int Id { get; set; }

    public SpeechEngine Engine { get; set; }

    public bool? SpokenReplies { get; set; }

    [MaxLength(SpeechFieldLimits.ReplyVoiceLength)]
    public string? ReplyVoice { get; set; }

    public bool? AiCorrection { get; set; }

    public bool? Cleanup { get; set; }

    [MaxLength(SpeechFieldLimits.RecognitionModelLength)]
    public string? RecognitionModel { get; set; }

    /// <summary>The quiet time that ends a recording; null when never chosen.</summary>
    public int? SpeechPauseMs { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
