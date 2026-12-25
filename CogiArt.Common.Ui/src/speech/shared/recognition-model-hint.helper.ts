// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the hint under the choice of the recognition model while the chosen one is not installed yet: it is being loaded,
 * the loading failed and the app tries again, only the speech service's admin key can load it, or the service refused it; until then the app listens with Parakeet. When Parakeet itself is the missing one,
 * nothing can stand in for it, so the general hint of the speech models applies. Null when the model is there or the state unknown.
 * @param chosen - The chosen recognition model
 * @param state - Where the installation of the chosen model stands; null before the first answer
 */
import { RecognitionModelKeys, SpeechModelKeys } from './speech-error-keys.constants';
import { RecognitionModel, SpeechModelInstallState } from './speech.constants';
import { RecognitionModelId } from './recognition-model.type';
import { SpeechModelInstallStateName } from './speech-model-install-state.type';

type HintKeys = typeof SpeechModelKeys | typeof RecognitionModelKeys;

const STATE_KEYS: Readonly<Partial<Record<SpeechModelInstallStateName, (keys: HintKeys) => string>>> = {
  [SpeechModelInstallState.INSTALLING]: keys => keys.INSTALLING,
  [SpeechModelInstallState.FAILED_WILL_RETRY]: keys => keys.RETRYING,
  [SpeechModelInstallState.NEEDS_ADMIN_KEY]: keys => keys.NEEDS_ADMIN_KEY,
  [SpeechModelInstallState.REFUSED]: keys => keys.REFUSED,
  [SpeechModelInstallState.NOT_INSTALLED]: keys => keys.MISSING,
};

export function recognitionModelHintKey(chosen: RecognitionModelId, state: SpeechModelInstallStateName | null): string | null {
  const keys = chosen === RecognitionModel.PARAKEET ? SpeechModelKeys : RecognitionModelKeys;
  return (state === null ? undefined : STATE_KEYS[state]?.(keys)) ?? null;
}
