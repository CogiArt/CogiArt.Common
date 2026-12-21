// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only


using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech;

/// <summary>
/// The tables of the speech area and the rules the database keeps on <c>speech_setting</c>: one row with the id
/// <see cref="SpeechFieldLimits.SingleRowId"/>, a voice of <see cref="SpeechVoiceIds.All"/> and a recognition model of
/// <see cref="SpeechModelIds.RecognitionChoices"/>.
/// </summary>
public static class SpeechTables
{
    public const string Setting = "speech_setting";
    public const string GlossaryEntry = "speech_glossary_entry";
    public const string SingleRowName = "ck_speech_setting_single_row";
    public const string ReplyVoiceName = "ck_speech_setting_reply_voice";
    public const string RecognitionModelName = "ck_speech_setting_recognition_model";

    public static string SingleRow { get; } = $"id = {SpeechFieldLimits.SingleRowId}";

    public static string ReplyVoice { get; } = $"reply_voice IN ({Quoted(SpeechVoiceIds.All)})";

    public static string RecognitionModel { get; } = $"recognition_model IN ({Quoted(SpeechModelIds.RecognitionChoices)})";

    private static string Quoted(IEnumerable<string> values) => string.Join(", ", values.Select(value => $"'{value}'"));
}
