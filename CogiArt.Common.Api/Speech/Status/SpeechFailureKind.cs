// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Why speech input did not produce text (and, in the status answer, why it is not ready). <c>NotConfigured</c>: no engine, or no
/// address; <c>Busy</c>: the speech service is busy, try again later; <c>Unreachable</c>: no answer (refused, not found, TLS failure,
/// timed out); <c>Refused</c>: the service answered with an error status (wrong key, not allowed, failed, redirected);
/// <c>BadAnswer</c>: the service answered success but with something that is no usable transcription. The answer of the service is
/// never handed on. <c>VoiceNotInstalled</c>: the speech service runs but the voice model is not installed (spoken replies only).
/// <c>ModelsInstalling</c>: the service refused because its models are still being installed by the app; <c>ModelsInstallRetrying</c>:
/// the installation failed and the app tries again by itself. <c>CloudKeyMissing</c>: a cloud model is chosen, but its provider is not
/// set up, is switched off or has no usable key; <c>CloudFailed</c>: the cloud provider refused, did not answer or answered unusably.
/// <c>NoLocalService</c>: the app runs without a local speech service (<see cref="KcSpeechOptions.LocalSttAvailable"/>), so there is no voice.
/// <c>ModelsInstallNeedsAdminKey</c>: a needed model is missing and only the service's admin key could install it (the app has none
/// or the service refused it); <c>ModelsInstallRefused</c>: the service refused to install a needed model;
/// <c>ModelsNotInstalled</c>: a needed model is missing until the owner asks for its installation. <c>LocalOnly</c>: a cloud model is
/// chosen, but the caller allowed only the configured speech service, so the recording was sent nowhere.
/// </summary>
public enum SpeechFailureKind
{
    NotConfigured = 0,
    Busy = 1,
    Unreachable = 2,
    Refused = 3,
    BadAnswer = 4,
    VoiceNotInstalled = 5,
    ModelsInstalling = 6,
    ModelsInstallRetrying = 7,
    CloudKeyMissing = 8,
    CloudFailed = 9,
    NoLocalService = 10,
    ModelsInstallNeedsAdminKey = 11,
    ModelsInstallRefused = 12,
    ModelsNotInstalled = 14,
    /// <summary>The provider of the chosen cloud model rests until its address is confirmed.</summary>
    ProviderResting = 13,
    LocalOnly = 15,
}
