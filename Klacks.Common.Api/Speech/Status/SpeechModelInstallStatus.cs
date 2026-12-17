// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Speech.Settings;

namespace Klacks.Common.Api.Speech.Status;

/// <summary>
/// The one shared answer to "where does the automatic installation of the speech models stand", written by the installer and read by
/// the speech routes (one instance for the whole application). It starts as <see cref="SpeechModelInstallState.Installing"/>: until
/// the first check after a start, a missing model is assumed to be on its way. <see cref="Explain"/> turns a refusal of the speech
/// service that a missing model causes into the calm kind the page shows while the models are still coming. It also knows which
/// models the service listed last, so a chosen recognition model that is still on its way never stops the speech input:
/// <see cref="RecognitionModelFor"/> names Parakeet until the chosen one is there.
/// </summary>
public sealed class SpeechModelInstallStatus
{
    private volatile int _current = (int)SpeechModelInstallState.Installing;
    private volatile IReadOnlySet<string> _installed = new HashSet<string>(StringComparer.Ordinal);

    public SpeechModelInstallState Current => (SpeechModelInstallState)_current;

    /// <summary>The models the speech service listed last (or the installer installed since).</summary>
    public IReadOnlySet<string> Installed => _installed;

    /// <param name="state">The new state</param>
    public void Set(SpeechModelInstallState state) => _current = (int)state;

    /// <param name="modelIds">All models the speech service has now</param>
    public void SetInstalled(IReadOnlySet<string> modelIds) => _installed = modelIds;

    /// <summary>The model to recognise with now: the chosen one when it is installed, otherwise Parakeet.</summary>
    /// <param name="chosen">The recognition model that applies</param>
    public string RecognitionModelFor(string chosen) => _installed.Contains(chosen) ? chosen : SpeechModelIds.Recognition;

    /// <summary>Where the chosen recognition model stands; one that was chosen a moment ago is on its way.</summary>
    /// <param name="chosen">The recognition model that applies</param>
    public SpeechModelInstallState StateOf(string chosen) =>
        _installed.Contains(chosen)
            ? SpeechModelInstallState.Ready
            : Current == SpeechModelInstallState.FailedWillRetry ? SpeechModelInstallState.FailedWillRetry : SpeechModelInstallState.Installing;

    /// <summary>
    /// The kind to report for a failure of the speech service: a refusal or a missing voice while the models are being installed is
    /// <see cref="SpeechFailureKind.ModelsInstalling"/>, after a failed installation <see cref="SpeechFailureKind.ModelsInstallRetrying"/>;
    /// any other kind, any kind once the models are ready, and any kind of a model that is installed (while another one is not)
    /// stays as it is.
    /// </summary>
    /// <param name="kind">The kind the speech service caused</param>
    /// <param name="modelId">The model that was asked</param>
    public SpeechFailureKind Explain(SpeechFailureKind kind, string modelId)
    {
        if (kind is not (SpeechFailureKind.Refused or SpeechFailureKind.VoiceNotInstalled) || _installed.Contains(modelId))
        {
            return kind;
        }

        return Current switch
        {
            SpeechModelInstallState.Installing => SpeechFailureKind.ModelsInstalling,
            SpeechModelInstallState.FailedWillRetry => SpeechFailureKind.ModelsInstallRetrying,
            _ => kind,
        };
    }
}
