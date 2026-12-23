// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>The cloud services in use or offered: those the owner is asked about and those agreed to.</summary>
public sealed record SpeechCloudVerdict(IReadOnlyList<SpeechCloudQuestion> Questions, IReadOnlyList<SpeechCloudQuestion> Agreed);
