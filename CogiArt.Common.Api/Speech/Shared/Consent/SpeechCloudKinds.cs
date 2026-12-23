// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>What a shared setting would newly send to a cloud service.</summary>
public static class SpeechCloudKinds
{
    /// <summary>The recordings, for speech recognition.</summary>
    public const string Recognition = "recognition";

    /// <summary>The recognised text, for correction and smoothing.</summary>
    public const string Correction = "correction";
}
