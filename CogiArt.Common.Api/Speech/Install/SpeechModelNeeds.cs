// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// Which models of the local speech service an app needs, and what is known about the pinned ones (the size of the archive, where the
/// speech service downloads it from and its licence, as Klacks.Stt pins them).
/// </summary>
internal static class SpeechModelNeeds
{
    private const string SherpaOnnxSource = "github.com/k2-fsa/sherpa-onnx";
    private const string RecognitionSource =
        "https://github.com/HeribertG/Klacks.Stt/releases/tag/speech-model-parakeet-tdt-0.6b-v3-int8-r1";

    private static readonly Dictionary<string, SpeechPinnedModel> Pinned = new(StringComparer.Ordinal)
    {
        [SpeechModelIds.Recognition] = new(487_638_082, RecognitionSource, "CC-BY-4.0 (NVIDIA)"),
        [SpeechModelIds.Ribbon] = new(508_471_871, "huggingface.co/OpenWhispr/ribbon-1", "AGPL-3.0 (OpenWhispr)"),
        [SpeechModelIds.Voice] = new(128_774_318, SherpaOnnxSource, "BigScience OpenRAIL-M (Supertone)"),
    };

    /// <summary>The needed models in the order they are installed: recognition (none for a cloud model), voice, the app's extra ids.</summary>
    internal static IReadOnlyList<string> For(string recognitionModel, KcSpeechOptions speech)
    {
        var needed = new List<string>();
        if (!SpeechModelIds.IsCloud(recognitionModel))
        {
            needed.Add(recognitionModel);
        }

        if (speech.InstallVoiceModel)
        {
            needed.Add(SpeechModelIds.Voice);
        }

        needed.AddRange(speech.AdditionalModelIds);
        return [.. needed.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>The needed models the owner is shown and can ask for: only pinned ones.</summary>
    internal static IReadOnlyList<string> Offered(string recognitionModel, KcSpeechOptions speech) =>
        [.. For(recognitionModel, speech).Where(Pinned.ContainsKey)];

    /// <param name="modelId">One of the ids of <see cref="Offered"/></param>
    internal static SpeechPinnedModel Describe(string modelId) => Pinned[modelId];
}
