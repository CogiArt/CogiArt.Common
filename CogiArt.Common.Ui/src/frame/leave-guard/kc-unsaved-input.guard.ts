// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Router guard for pages with input that is saved by a command: while a card reports unsaved input or a value shown only once, or
 * KC_SECTIONS_CONFIG.hasUnsavedInput of the app answers true, leaving the page asks "Discard changes?". An app adds it to the routes
 * of those pages as canDeactivate. Closing or reloading the window is not its job: KcUnsavedInputService asks
 * then, fed with the app's predicate by KcAppFrameComponent.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { injectKcUnsavedState } from './kc-inject-unsaved-state.helper';
import { KcLeaveQuestionService } from './kc-leave-question.service';

export const kcUnsavedInputGuard: CanDeactivateFn<unknown> = () => {
  const question = inject(KcLeaveQuestionService);
  const state = injectKcUnsavedState()();
  return state === null ? true : question.ask(state === 'once');
};
