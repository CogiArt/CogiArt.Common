// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;

namespace Klacks.Common.Demo.Api.FakeLlm;

/// <summary>
/// The tasks the demo lets the owner give their own model: writing (label from the demo's texts) and the correction of the speech input
/// (label from the library).
/// </summary>
public static class DemoLlmTasks
{
    public const string Writing = "writing";
    public const string WritingLabelKey = "demo.task.writing";
    public const string SpeechCorrectionLabelKey = "ai-settings.task.label.speech-correction";

    public static IList<KcLlmTask> All =>
    [
        new KcLlmTask(Writing, WritingLabelKey),
        new KcLlmTask(LlmTaskKeys.SpeechCorrection, SpeechCorrectionLabelKey),
    ];
}
