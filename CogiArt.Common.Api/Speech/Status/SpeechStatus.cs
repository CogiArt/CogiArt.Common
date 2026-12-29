// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Whether speech input can be used now.
/// </summary>
/// <param name="Engine">The stored engine</param>
/// <param name="Ready">True when the engine is set up and its service answered the health check</param>
/// <param name="Reason">Why it is not ready: <c>NotConfigured</c>, <c>Unreachable</c> or <c>Refused</c>; null when ready</param>
/// <param name="PauseMs">The quiet time that ends a recording; null when never chosen</param>
/// <param name="ChosenModel">Whether the chosen recognition model is installed; until it is, Parakeet answers when it is there</param>
/// <param name="MissingModels">The needed models of the local service that are not there; null when none is known to be missing</param>
/// <param name="CloudConsentNeeded">True while a shared cloud service waits for the owner's consent</param>
/// <param name="LocalRecognition">True when recordings go to the configured speech service, ready or not; left out of the answer with a
/// cloud model or without recognition</param>
public sealed record SpeechStatus(SpeechEngine Engine, bool Ready, SpeechFailureKind? Reason, SpeechModelInstallState ChosenModel, int? PauseMs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool CloudConsentNeeded = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SpeechMissingModel>? MissingModels = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LocalRecognition = false);
