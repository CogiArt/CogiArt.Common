// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of a task that runs without a model rather than with the default one; null for a task that falls back to the default.
 * @param task - The task
 */
import { LlmTask } from './llm-task.interface';
import { TaskNoModelTexts } from './task-no-model-texts.interface';

const SPEECH_TASK_NO_MODEL_TEXTS: Readonly<Record<string, TaskNoModelTexts>> = {
  'speech-correction': { option: 'ai-settings.task.no-correction-option', hint: 'ai-settings.task.no-correction-hint' },
  'speech-postprocess': { option: 'ai-settings.task.no-postprocess-option', hint: 'ai-settings.task.no-postprocess-hint' },
};
const NO_MODEL_TEXTS: TaskNoModelTexts = { option: 'ai-settings.task.no-model-option', hint: 'ai-settings.task.no-model-hint' };

export const taskNoModelTexts = (task: LlmTask): TaskNoModelTexts | null =>
  task.fallbackToDefault !== false ? null : (SPEECH_TASK_NO_MODEL_TEXTS[task.taskKey] ?? NO_MODEL_TEXTS);
