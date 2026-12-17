// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Speech.Status;

/// <summary>
/// Where the automatic installation of the speech models stands. <c>Installing</c>: not yet known to be complete (also before the
/// first check after a start) or a model is being downloaded; <c>Ready</c>: the speech service lists the chosen recognition model and the voice;
/// <c>FailedWillRetry</c>: the speech service did not answer or refused an installation, the app tries again by itself;
/// <c>NotNeeded</c>: speech is switched off.
/// </summary>
public enum SpeechModelInstallState
{
    Installing = 0,
    Ready = 1,
    FailedWillRetry = 2,
    NotNeeded = 3,
}
