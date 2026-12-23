// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// Change of the speech settings. <c>Engine</c> is required and a defined value of the enum.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>None</c> switches speech off</param>
/// <param name="SpokenReplies">Whether answers are read aloud; null keeps the value that applies</param>
/// <param name="ReplyVoice">The voice that reads them, one of the ten voice ids; null keeps the voice that applies</param>
/// <param name="AiCorrection">Whether the recognised text of the assistant bar is corrected by the default model; null keeps the value that applies</param>
/// <param name="Cleanup">Whether the recognised German text of the assistant bar is cleaned by the local cleanup service; null keeps the value that applies</param>
/// <param name="RecognitionModel">The model that turns speech into text, one of <see cref="SpeechModelIds.RecognitionChoices"/>; null keeps the model that applies</param>
/// <param name="RecognitionHost">The host shown for a cloud model being chosen (<c>cloudModelHosts</c>); a choice with another or none is refused
/// with 409</param>
public sealed class SpeechSettingsInput
{
    [Required]
    [EnumDataType(typeof(SpeechEngine))]
    public SpeechEngine? Engine { get; set; }

    public bool? SpokenReplies { get; set; }

    [MaxLength(SpeechFieldLimits.ReplyVoiceLength)]
    public string? ReplyVoice { get; set; }

    public bool? AiCorrection { get; set; }

    public bool? Cleanup { get; set; }

    [Range(SpeechFieldLimits.MinPauseMs, SpeechFieldLimits.MaxPauseMs)]
    public int? PauseMs { get; set; }

    [MaxLength(SpeechFieldLimits.RecognitionModelLength)]
    public string? RecognitionModel { get; set; }

    [MaxLength(SpeechFieldLimits.HostLength)]
    public string? RecognitionHost { get; set; }
}
