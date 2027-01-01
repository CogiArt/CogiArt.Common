// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ends a recording nobody can see: while the microphone of a bar starts, records or listens for a speech interruption, or a
 * conversation mode runs (also while it waits for the answer or reads it, as it opens the microphone again afterwards), the bar looks
 * whether it is still on the screen, for example a page may have hidden it by its styles. Gone for a few looks in a row, so not while
 * it is only drawn anew, its speech is told once to end as for a folded bar, and the bar looks on until it is shown again, which it
 * says too. A bar a frame draws elsewhere is never on the screen and does not judge; the drawn one does and tells the app. A browser
 * without checkVisibility never looks away. It looks outside the Angular zone, so an app with zone.js stays stable meanwhile, and
 * acts inside it. Call it in an injection context of the bar.
 * @param bar - The element of the bar
 * @param speech - The microphone of the bar, null without one
 * @param drawnElsewhere - True while a frame draws this bar
 */
import { computed, effect, inject, NgZone, untracked } from '@angular/core';
import type { SpeechInputController } from '../speech/input/speech-input.controller';
import { KC_BAR_HIDDEN_CHECK_MS, KC_BAR_HIDDEN_CHECKS } from './kc-bar.constants';

export function kcEndHiddenRecording(bar: HTMLElement, speech: () => SpeechInputController | null, drawnElsewhere: () => boolean): void {
  const zone = inject(NgZone);
  const open = (): boolean => {
    const microphone = speech();
    const phase = microphone?.phase();
    return phase === 'starting' || phase === 'recording' || microphone?.listening?.() === true || microphone?.conversationRuns?.() === true;
  };
  const watching = computed(() => open() || speech()?.barUnseen?.() === true);
  effect((onCleanup) => {
    if (!watching()) return;
    let misses = 0;
    const look = zone.runOutsideAngular(() => setInterval(() => {
      if (drawnElsewhere()) {
        misses = 0;
        return;
      }
      if (bar.checkVisibility?.({ visibilityProperty: true }) === false) {
        misses++;
        if (misses === KC_BAR_HIDDEN_CHECKS && untracked(open)) zone.run(() => speech()?.endForHiddenBar());
        return;
      }
      misses = 0;
      if (speech()?.barUnseen?.() === true) zone.run(() => speech()?.barShown());
    }, KC_BAR_HIDDEN_CHECK_MS));
    onCleanup(() => clearInterval(look));
  });
}
