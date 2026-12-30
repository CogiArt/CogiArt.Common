// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The reference of one speech setting for the protected window: what a refused change was, written so that an address of a step can
 * carry it, and read back into the change. An unreadable reference gives null.
 * @param request - The change that was refused
 * @param reference - The reference to read
 */
import { kcDecodeWindowReference, kcEncodeWindowReference } from '../../llm/shared/llm-window-reference.helper';
import { SPEECH_VOICE_OPTIONS } from './speech-voices.constants';
import { RecognitionModel, SpeechEngine } from './speech.constants';
import { UpdateSpeechSettingsRequest } from './update-speech-settings-request.interface';

export const KC_SPEECH_WINDOW_STEP = 'speech-setting';
/** Before the kind of a cloud question: the agreement to it. */
export const KC_SPEECH_AGREE_STEP = 'agree-';

export function kcSpeechStepReference(request: UpdateSpeechSettingsRequest): string {
  if (request.pauseMs !== undefined) return `pause-${request.pauseMs}`;
  if (request.aiCorrection !== undefined) return `correction-${request.aiCorrection ? 'on' : 'off'}`;
  if (request.cleanup !== undefined) return `cleanup-${request.cleanup ? 'on' : 'off'}`;
  if (request.replyVoice !== undefined) return `voice-${kcEncodeWindowReference(request.replyVoice)}`;
  if (request.recognitionModel !== undefined) return `model-${request.engine}-${kcEncodeWindowReference(request.recognitionModel)}`;
  return `engine-${request.engine}`;
}

export function kcSpeechStepRequest(reference: string, current: UpdateSpeechSettingsRequest['engine']): UpdateSpeechSettingsRequest | null {
  const engines = Object.values(SpeechEngine);
  const [head, ...rest] = reference.split('-');
  const value = rest.join('-');
  if (head === 'pause' && /^\d{1,6}$/.test(value)) return { engine: current, pauseMs: Number(value) };
  if ((head === 'correction' || head === 'cleanup') && (value === 'on' || value === 'off')) {
    return head === 'correction' ? { engine: current, aiCorrection: value === 'on' } : { engine: current, cleanup: value === 'on' };
  }
  if (head === 'voice') {
    const replyVoice = SPEECH_VOICE_OPTIONS.find((voice) => voice.id === kcDecodeWindowReference(value))?.id;
    return replyVoice === undefined ? null : { engine: current, replyVoice };
  }
  const engine = engines.find((candidate) => candidate === rest[0]);
  if (engine === undefined) return null;
  if (head === 'engine' && rest.length === 1) return { engine };
  const id = kcDecodeWindowReference(rest.slice(1).join('-'));
  const recognitionModel = Object.values(RecognitionModel).find((candidate) => candidate === id);
  return head === 'model' && recognitionModel !== undefined ? { engine, recognitionModel } : null;
}
