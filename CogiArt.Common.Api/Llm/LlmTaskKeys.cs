// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// The task keys the library itself knows (the default speech correction and the merged speech post-processing use them when the app
/// declares them), the keys that never fall back to the default model and the shape every task key must have.
/// </summary>
public static class LlmTaskKeys
{
    public const string SpeechCorrection = "speech-correction";

    public const string SpeechPostProcess = "speech-postprocess";

    /// <summary>The tasks that wait on their answer within the short deadline of dictation: they never fall back to the default model
    /// and a fast model is recommended for them.</summary>
    public static IReadOnlyList<string> SpeechTasks { get; } = [SpeechCorrection, SpeechPostProcess];

    /// <summary>True for a task of <see cref="SpeechTasks"/>.</summary>
    /// <param name="key">A task key</param>
    public static bool IsSpeechTask(string key) => SpeechTasks.Contains(key, StringComparer.Ordinal);

    public const string KeyPattern = @"^[a-z0-9]+(-[a-z0-9]+)*\z";

    public const int MaxKeyLength = 50;
}