// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the hint under the choice of the recognition model while the chosen one is not installed yet: it is being loaded,
 * or the loading failed and the app tries again; until then the app listens with Parakeet. When Parakeet itself is the missing one,
 * nothing can stand in for it, so the general hint of the speech models applies. Null when the model is there or the state unknown.
 * @param chosen - The chosen recognition model
 * @param state - Where the installation of the chosen model stands; null before the first answer
 */
import { RecognitionModelKeys, SpeechModelKeys } from './speech-error-keys.constants';
import { RecognitionModel, SpeechModelInstallState } from './speech.constants';
import { RecognitionModelId } from './recognition-model.type';
import { SpeechModelInstallStateName } from './speech-model-install-state.type';

export function recognitionModelHintKey(chosen: RecognitionModelId, state: SpeechModelInstallStateName | null): string | null {
  const keys = chosen === RecognitionModel.PARAKEET ? SpeechModelKeys : RecognitionModelKeys;
  if (state === SpeechModelInstallState.INSTALLING) return keys.INSTALLING;
  return state === SpeechModelInstallState.FAILED_WILL_RETRY ? keys.RETRYING : null;
}
