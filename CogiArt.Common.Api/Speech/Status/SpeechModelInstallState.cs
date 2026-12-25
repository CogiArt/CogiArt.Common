// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Where the installation of the speech models stands. <c>NotInstalled</c>: a needed model is missing and nothing loads it until the owner asks for it (<c>KcSpeechOptions.AutoInstallModels</c> off). <c>Installing</c>: not yet known to be complete (also before the
/// first check after a start) or a model is being downloaded; <c>Ready</c>: the speech service lists the chosen recognition model and the voice;
/// <c>FailedWillRetry</c>: the speech service did not answer or refused an installation, the app tries again by itself;
/// <c>NotNeeded</c>: speech is switched off; <c>NeedsAdminKey</c>: a needed model is missing and the app has no installation key, or
/// the service did not accept it (401/403); not tried again in this process with that key; <c>Refused</c>: the service refused a
/// needed model for good (unknown id, a 4xx other than 408 and 429); not tried again until the speech settings change. In both refused states the model list is still read every
/// <c>KcSpeechOptions.InstallRecheckInterval</c>, so a model an admin installed by hand turns the state to <c>Ready</c>.
/// </summary>
public enum SpeechModelInstallState
{
    Installing = 0,
    Ready = 1,
    FailedWillRetry = 2,
    NotNeeded = 3,
    NeedsAdminKey = 4,
    Refused = 5,
    NotInstalled = 6,
}
