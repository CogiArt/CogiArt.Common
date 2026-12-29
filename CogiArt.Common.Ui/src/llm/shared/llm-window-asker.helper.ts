// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the frame for the small window of one step and, once the person is back, reads the lists again and puts the focus back.
 * A reference the window cannot be asked with leads to the own page instead. Call in an injection context.
 * @param at - The server that takes the change, as the frame knows it
 * @param kind - The step
 * @param reference - What the step is about
 * @param reload - Reads what may have changed
 */
import { DOCUMENT, inject } from '@angular/core';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { kcOwnPageOpener } from '../../frame/own-page/kc-own-page-opener.helper';
import { KC_LLM_WINDOW_REFERENCE } from './llm-window-step.constants';

export function kcLlmWindowAsker(card: HTMLElement): (at: string, kind: string, reference: string, reload: () => void) => void {
  const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  const document = inject(DOCUMENT);
  const openOwnPage = kcOwnPageOpener();
  // A second click while the window is being asked for must not ask again.
  let asking = false;
  return (at, kind, reference, reload) => {
    if (outside === null || !KC_LLM_WINDOW_REFERENCE.test(reference)) {
      openOwnPage();
      return;
    }
    if (asking) return;
    asking = true;
    const opener = document.activeElement as HTMLElement | null;
    void outside.confirm({ at, kind, ref: reference }).then(() => {
      asking = false;
      reload();
      // The frame takes its cover away with its next drawing; before that nothing below it takes the focus.
      document.defaultView?.requestAnimationFrame(() => {
        if (opener?.isConnected) opener.focus();
        else focusCardHeading(card);
      });
    }, () => (asking = false));
  };
}
