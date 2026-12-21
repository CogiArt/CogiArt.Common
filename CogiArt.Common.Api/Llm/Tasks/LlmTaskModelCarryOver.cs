// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// The statement an app runs once in its own migration when it switches its speech post-processing to the merged task: it moves the
/// stored model choice of <see cref="LlmTaskKeys.SpeechCorrection"/> to <see cref="LlmTaskKeys.SpeechPostProcess"/>, only while no
/// choice for the post-processing exists (a choice already made there is never overwritten; both rows then stay). Run again it changes
/// nothing, because the correction row is gone, so a later "no model" of the owner stays. The library never runs it.
/// </summary>
public static class LlmTaskModelCarryOver
{
    public const string SpeechCorrectionToPostProcessSql =
        "UPDATE " + LlmTables.TaskModel + " SET task_key = '" + LlmTaskKeys.SpeechPostProcess + "' "
        + "WHERE task_key = '" + LlmTaskKeys.SpeechCorrection + "' "
        + "AND NOT EXISTS (SELECT 1 FROM " + LlmTables.TaskModel + " WHERE task_key = '" + LlmTaskKeys.SpeechPostProcess + "')";
}
