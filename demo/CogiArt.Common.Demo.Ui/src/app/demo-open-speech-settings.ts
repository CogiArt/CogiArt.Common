// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The demo's speech settings opener (KC_SPEECH_SETTINGS_OPENER): the speech settings card is on the same page, so it scrolls the
 * card into view and puts the focus on it, where the recognition model is chosen.
 */
import { DEMO_SPEECH_SETTINGS_CARD_ID } from './demo.constants';

export const demoOpenSpeechSettings = (): void => {
  const card = document.getElementById(DEMO_SPEECH_SETTINGS_CARD_ID);
  if (card === null) return;
  card.scrollIntoView({ behavior: 'smooth', block: 'start' });
  if (!card.hasAttribute('tabindex')) card.setAttribute('tabindex', '-1');
  card.focus({ preventScroll: true });
};
