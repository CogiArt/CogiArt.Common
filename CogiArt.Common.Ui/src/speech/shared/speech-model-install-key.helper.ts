// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the calm hint for a speech failure that only means "the speech models are not there yet": still being
 * installed by the app, the installation failed and the app tries again by itself, only the speech service's admin key can install
 * them, or the service refused them; null for every other kind.
 * @param kind - The failure kind the API named, or null when it named none
 */
import { SpeechModelKeys } from './speech-error-keys.constants';
import { SpeechFailureKind } from './speech.constants';

const KEYS: Readonly<Record<string, string>> = {
  [SpeechFailureKind.MODELS_INSTALLING]: SpeechModelKeys.INSTALLING,
  [SpeechFailureKind.MODELS_INSTALL_RETRYING]: SpeechModelKeys.RETRYING,
  [SpeechFailureKind.MODELS_INSTALL_NEEDS_ADMIN_KEY]: SpeechModelKeys.NEEDS_ADMIN_KEY,
  [SpeechFailureKind.MODELS_INSTALL_REFUSED]: SpeechModelKeys.REFUSED,
  [SpeechFailureKind.MODELS_NOT_INSTALLED]: SpeechModelKeys.MISSING,
};

export function speechModelInstallKey(kind: string | null | undefined): string | null {
  return typeof kind === 'string' && Object.hasOwn(KEYS, kind) ? KEYS[kind] : null;
}
