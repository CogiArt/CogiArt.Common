// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Speech.PostProcess;

namespace CogiArt.Common.Demo.Api.FakeLlm;

/// <summary>
/// The tasks the demo lets the owner give their own model: writing (label from the demo's texts) and the speech task of its
/// post-processing (label from the library): the correction of the speech input, or with the merged post-processing the task
/// speech-postprocess in its place.
/// </summary>
public static class DemoLlmTasks
{
    public const string Writing = "writing";
    public const string WritingLabelKey = "demo.task.writing";
    public const string SpeechCorrectionLabelKey = "ai-settings.task.label.speech-correction";
    public const string SpeechPostProcessLabelKey = "ai-settings.task.label.speech-postprocess";

    /// <param name="postProcessing">How the demo post-processes a recognised text</param>
    public static IList<KcLlmTask> For(SpeechPostProcessingMode postProcessing) =>
    [
        new KcLlmTask(Writing, WritingLabelKey),
        postProcessing == SpeechPostProcessingMode.Merged
            ? new KcLlmTask(LlmTaskKeys.SpeechPostProcess, SpeechPostProcessLabelKey)
            : new KcLlmTask(LlmTaskKeys.SpeechCorrection, SpeechCorrectionLabelKey),
    ];
}
