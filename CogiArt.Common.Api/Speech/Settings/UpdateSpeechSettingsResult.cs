// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

public enum UpdateSpeechSettingsResult
{
    Updated = 0,
    ReplyVoiceNotAllowed = 1,
    RecognitionModelNotAllowed = 2,
    ManagedElsewhere = 3,
    /// <summary>A cloud model was chosen with another host than it has now, or with none.</summary>
    CloudHostChanged = 4,
    /// <summary>A session opened with a recovery code may not agree to a cloud service.</summary>
    CloudConsentRestricted = 5,
    /// <summary>Stored, and the owner agreed to a cloud service with it.</summary>
    UpdatedAndCloudAgreed = 6,
    /// <summary>Speech or its text would go to a cloud service anew, and the owner has not proven to be there; nothing is stored.</summary>
    ProofNeeded = 7,
}
