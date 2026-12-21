// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Status;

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
    private volatile string? _refusedInstallKey;

    public SpeechModelInstallState Current => (SpeechModelInstallState)_current;

    /// <summary>The models the speech service listed last (or the installer installed since).</summary>
    public IReadOnlySet<string> Installed => _installed;

    /// <summary>
    /// Remembers that the service refused this installation key (null: the keyless installation), so it is not used again in this
    /// process.
    /// </summary>
    /// <param name="installKey">The refused key, null for none; only its fingerprint is kept</param>
    public void MarkInstallKeyRefused(string? installKey) => _refusedInstallKey = Fingerprint(installKey);

    /// <param name="installKey">The configured installation key, null for none (the keyless installation)</param>
    public bool IsInstallKeyRefused(string? installKey) =>
        _refusedInstallKey is { } refused && string.Equals(refused, Fingerprint(installKey), StringComparison.Ordinal);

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
            : Current is SpeechModelInstallState.FailedWillRetry or SpeechModelInstallState.NeedsAdminKey or SpeechModelInstallState.Refused
                ? Current
                : SpeechModelInstallState.Installing;

    /// <summary>
    /// The kind to report for a failure of the speech service: a refusal or a missing voice while the models are being installed is
    /// <see cref="SpeechFailureKind.ModelsInstalling"/>, after a failed installation <see cref="SpeechFailureKind.ModelsInstallRetrying"/>,
    /// without an accepted installation key <see cref="SpeechFailureKind.ModelsInstallNeedsAdminKey"/>, after a refusal for good
    /// <see cref="SpeechFailureKind.ModelsInstallRefused"/>;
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
            SpeechModelInstallState.NeedsAdminKey => SpeechFailureKind.ModelsInstallNeedsAdminKey,
            SpeechModelInstallState.Refused => SpeechFailureKind.ModelsInstallRefused,
            _ => kind,
        };
    }

    private static string Fingerprint(string? installKey) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(installKey?.Trim() ?? string.Empty)));
}
