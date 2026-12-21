// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Transcription;

/// <summary>
/// The one time budget of the post-processing of a recognised text: the local cleanup and the AI correction together get
/// <see cref="DeadlineMilliseconds"/> after the name list. The correction gets what the cleanup left; when less than
/// <see cref="MinCorrectionMilliseconds"/> is left it is not started and the text stays as the name list made it.
/// </summary>
public static class SpeechPostProcessingLimits
{
    public const int DeadlineMilliseconds = 3000;
    public const int MinCorrectionMilliseconds = 500;

    public static TimeSpan Deadline { get; } = TimeSpan.FromMilliseconds(DeadlineMilliseconds);

    public static TimeSpan MinCorrection { get; } = TimeSpan.FromMilliseconds(MinCorrectionMilliseconds);
}
