// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// Texts of the validation errors the speech routes add themselves. Like every rule text of this API they name the field and the rule
/// only and never repeat a submitted value.
/// </summary>
public static class SpeechErrorTexts
{
    public const string BodyKey = "$";
    public const string BodyNotValid = "The body is not a valid JSON request.";
    public const string ReplyVoiceKey = "ReplyVoice";
    public const string RecognitionModelKey = "RecognitionModel";
    public const string ReplyVoiceNotAllowed = "The field ReplyVoice is not an allowed voice.";
    public const string RecognitionModelNotAllowed = "The field RecognitionModel is not an allowed model.";
    public const string TextKey = "Text";
    public const string ModelIdsKey = "ModelIds";
    public const string ModelIdsNotOffered = "The field ModelIds must name only models that are shown as missing.";
    public const string CloudHostChangedTitle = "The address of this cloud service is not the one that was shown.";
    public const string ManagedElsewhereTitle = "speechManagedElsewhere";
    public const string TextTooLong = "The field Text is too long once it is prepared for the voice.";
}
