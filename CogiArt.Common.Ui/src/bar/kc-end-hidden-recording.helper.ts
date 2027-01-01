// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ends a recording nobody can see: while the microphone of a bar starts or records, or a conversation mode runs (also while it waits
 * for the answer or reads it, as it opens the microphone again afterwards), the bar looks whether it is still on the screen,
 * for example a page may have hidden it by its styles. Gone for a few looks in a row, so not while it is only drawn anew, its speech
 * is told once to end as for a folded bar. A bar a frame draws elsewhere is never on the screen and does not look; the drawn one does
 * and tells the app. A browser without checkVisibility never looks away. Call it in an injection context of the bar.
 * @param bar - The element of the bar
 * @param speech - The microphone of the bar, null without one
 * @param drawnElsewhere - True while a frame draws this bar
 */
import { computed, effect } from '@angular/core';
import type { SpeechInputController } from '../speech/input/speech-input.controller';
import { KC_BAR_HIDDEN_CHECK_MS, KC_BAR_HIDDEN_CHECKS } from './kc-bar.constants';

export function kcEndHiddenRecording(bar: HTMLElement, speech: () => SpeechInputController | null, drawnElsewhere: () => boolean): void {
  const hearing = computed(() => {
    const microphone = speech();
    const phase = microphone?.phase();
    return phase === 'starting' || phase === 'recording' || microphone?.conversationRuns?.() === true;
  });
  effect((onCleanup) => {
    if (!hearing()) return;
    let misses = 0;
    const look = setInterval(() => {
      const gone = !drawnElsewhere() && bar.checkVisibility?.({ visibilityProperty: true }) === false;
      misses = gone ? misses + 1 : 0;
      if (misses < KC_BAR_HIDDEN_CHECKS) return;
      clearInterval(look);
      speech()?.endForHiddenBar();
    }, KC_BAR_HIDDEN_CHECK_MS);
    onCleanup(() => clearInterval(look));
  });
}
