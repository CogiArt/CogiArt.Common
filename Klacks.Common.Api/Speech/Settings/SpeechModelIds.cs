// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Speech.Settings;

/// <summary>
/// The ids of the models of the local speech service (Klacks.Stt) as the service names them: <see cref="Recognition"/> turns
/// speech into text (Parakeet, CC-BY-4.0 by NVIDIA; the default) and so does <see cref="Ribbon"/> (Ribbon 1, AGPL-3.0 by OpenWhispr);
/// the owner's choice is one of <see cref="RecognitionChoices"/>, which the database enforces as well. <see cref="Voice"/> reads text aloud (Supertonic, BigScience OpenRAIL-M by
/// Supertone). <see cref="All"/> is what an installer installs while the owner has chosen nothing, in that order.
/// </summary>
public static class SpeechModelIds
{
    public const string Recognition = "parakeet-tdt-0.6b-v3-int8";
    public const string Ribbon = "ribbon-1-int8";
    public const string Voice = "supertonic-3-int8";

    public static IReadOnlyList<string> All { get; } = [Recognition, Voice];

    /// <summary>The models speech input needs before the install state counts as ready.</summary>
    public static IReadOnlyList<string> Required { get; } = [Recognition];

    /// <summary>The cloud recognition of a provider whose key the owner stored; the recording then leaves the house.</summary>
    public const string CloudOpenAi = "cloud-openai";
    public const string CloudMistral = "cloud-mistral";
    public const string CloudGroq = "cloud-groq";

    public static IReadOnlyList<string> CloudChoices { get; } = [CloudOpenAi, CloudMistral, CloudGroq];

    public static IReadOnlyList<string> RecognitionChoices { get; } = [Recognition, Ribbon, .. CloudChoices];

    /// <param name="modelId">A recognition model</param>
    public static bool IsCloud(string modelId) => CloudChoices.Contains(modelId, StringComparer.Ordinal);
}
