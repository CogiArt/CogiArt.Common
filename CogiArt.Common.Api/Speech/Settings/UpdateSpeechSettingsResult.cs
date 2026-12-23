// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

public enum UpdateSpeechSettingsResult
{
    Updated = 0,
    ReplyVoiceNotAllowed = 1,
    RecognitionModelNotAllowed = 2,
    ManagedElsewhere = 3,
}
