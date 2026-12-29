// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.Speech.Shared.Consent;

namespace CogiArt.Common.Api.Speech.Settings;

/// <summary>
/// The speech settings as the web UI sees them: the ones that apply, the defaults when nothing is stored.
/// </summary>
/// <param name="Engine">The engine for speech input; <c>LocalStt</c> when nothing is stored</param>
/// <param name="SpokenReplies">Whether answers are read aloud</param>
/// <param name="ReplyVoice">The voice that reads them</param>
/// <param name="AiCorrection">Whether the recognised text of the assistant bar is corrected by the default model; on when nothing is stored</param>
/// <param name="Cleanup">Whether the recognised German text of the assistant bar is cleaned by the local cleanup service; off when nothing is stored</param>
/// <param name="CleanupService">Whether a local cleanup service is configured and answers its health check</param>
/// <param name="CleanupOftenSlow">True while at least half of the recent cleanups ran into the time limit (the text then stayed as recognised)</param>
/// <param name="RecognitionModel">The model that turns speech into text; Parakeet when nothing is stored</param>
/// <param name="UsableCloudModels">The cloud models that can be chosen: their provider is set up, switched on and has its key</param>
/// <param name="LocalModelsAvailable">False when the app runs without a local speech service: only cloud models can be chosen</param>
/// <param name="PostProcessMerged">True when the app post-processes with one merged call (smoothing and correction) of the model chosen
/// for it in place of the local cleanup and the AI correction; the AI correction switch then starts that call</param>
/// <param name="PauseMs">The quiet time that ends a recording; null when never chosen</param>
/// <param name="Managed">True while the settings come from a linked app; they cannot be changed here</param>
/// <param name="LocalServiceMissing">The linked app recognises speech locally and this device has no local speech service</param>
/// <param name="SettingsOnly">The app holds the settings and neither recognises nor reads aloud, so there is no status to show</param>
/// <param name="CloudQuestions">Cloud services of the shared settings the owner has not agreed to; the own choice applies until then</param>
/// <param name="CloudAgreed">The cloud services in use by the owner's agreement, which can be taken back</param>
/// <param name="CloudModelHosts">The host of each usable cloud model, where choosing one is an agreement; null otherwise</param>
/// <param name="CloudModelRecipients">The host of each usable cloud model where choosing one is no agreement, for showing only</param>
public sealed record SpeechSettingsSummary(
    SpeechEngine Engine,
    bool SpokenReplies,
    string ReplyVoice,
    bool AiCorrection,
    bool Cleanup,
    SpeechCleanupServiceState CleanupService,
    bool CleanupOftenSlow,
    string RecognitionModel,
    IReadOnlyList<string> UsableCloudModels,
    bool LocalModelsAvailable,
    bool PostProcessMerged = false,
    int? PauseMs = null,
    bool Managed = false,
    bool LocalServiceMissing = false,
    bool SettingsOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SpeechCloudQuestion>? CloudQuestions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SpeechCloudQuestion>? CloudAgreed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SpeechCloudModelHost>? CloudModelHosts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SpeechCloudModelHost>? CloudModelRecipients = null);
