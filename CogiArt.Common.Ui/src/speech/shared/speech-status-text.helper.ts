// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the one-line text for the state of the speech recognition: ready, or the reason it is not (not set up,
 * the service does not answer, the service refused). A chosen cloud model has texts of its own: it needs no model on the computer running the app
 * (chosenModel), and its provider is not asked, so the text only says that it is set up, or that its key is missing.
 * Where its provider rests, the card that confirms the new address is named only while the app shows it. Null while the state is not known.
 * @param status - The answer of the status route; null before the first answer
 */
import { KC_SOURCE_CARD_TITLE_AT_HOUSE_KEY, KC_SOURCE_CARD_TITLE_KEY } from '../../core/linked/kc-source-card-title.helper';
import { kcShownSourceCardTitleKey } from '../../core/linked/kc-source-card.state';
import { SpeechModelInstallState, SpeechReason } from './speech.constants';
import { SpeechStatusKeys } from './speech-error-keys.constants';
import { SpeechStatus } from './speech-status.interface';

const REASON_KEYS: Readonly<Record<string, string>> = {
  [SpeechReason.UNREACHABLE]: SpeechStatusKeys.UNREACHABLE,
  [SpeechReason.REFUSED]: SpeechStatusKeys.REFUSED,
  [SpeechReason.CLOUD_KEY_MISSING]: SpeechStatusKeys.CLOUD_KEY_MISSING,
  [SpeechReason.NO_LOCAL_SERVICE]: SpeechStatusKeys.NO_LOCAL_SERVICE,
};

const RESTING_KEYS: Readonly<Record<string, string>> = {
  [KC_SOURCE_CARD_TITLE_KEY]: SpeechStatusKeys.PROVIDER_RESTING_CARD,
  [KC_SOURCE_CARD_TITLE_AT_HOUSE_KEY]: SpeechStatusKeys.PROVIDER_RESTING_CARD_HOUSE,
};

function restingKey(): string {
  const card = kcShownSourceCardTitleKey();
  return (card === null ? undefined : RESTING_KEYS[card]) ?? SpeechStatusKeys.PROVIDER_RESTING;
}

export function speechStatusTextKey(status: SpeechStatus | null): string | null {
  if (status === null) return null;
  if (status.ready) return status.chosenModel === SpeechModelInstallState.NOT_NEEDED ? SpeechStatusKeys.CLOUD_READY : SpeechStatusKeys.READY;
  if (status.reason === SpeechReason.PROVIDER_RESTING) return restingKey();
  return (status.reason === null ? undefined : REASON_KEYS[status.reason]) ?? SpeechStatusKeys.NOT_CONFIGURED;
}
