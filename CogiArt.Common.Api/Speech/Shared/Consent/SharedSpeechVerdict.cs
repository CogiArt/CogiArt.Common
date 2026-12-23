// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>The shared settings as far as they may apply here, and what still waits for the owner.</summary>
/// <param name="Applies">The settings that apply</param>
/// <param name="Questions">The services the owner is asked about</param>
public sealed record SharedSpeechVerdict(SharedSpeechSettings Applies, IReadOnlyList<SpeechCloudQuestion> Questions, IReadOnlyList<SpeechCloudQuestion> Agreed);
