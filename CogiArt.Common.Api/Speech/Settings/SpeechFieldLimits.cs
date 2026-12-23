// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// The column lengths of <c>speech_setting</c>, the id of its one row, and the largest body of a settings change (the same limit the
/// apps keep for a request that may carry a secret).
/// </summary>
public static class SpeechFieldLimits
{
    public const int ReplyVoiceLength = 16;
    public const int HostLength = 255;
    public const int RecognitionModelLength = 40;
    public const int SingleRowId = 1;
    public const int MinPauseMs = 500;
    public const int MaxPauseMs = 3000;
    public const int MaxSettingsBodyBytes = 16 * 1024;
}
