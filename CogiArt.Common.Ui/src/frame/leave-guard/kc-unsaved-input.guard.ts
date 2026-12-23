// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Router guard for pages with input that is saved by a command: while KC_SECTIONS_CONFIG.hasUnsavedInput answers true, leaving
 * the page asks "Discard changes?". An app adds it to the routes of those pages as canDeactivate. It does not act when the
 * program or the browser tab is closed.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { KcLeaveQuestionService } from './kc-leave-question.service';

export const kcUnsavedInputGuard: CanDeactivateFn<unknown> = () =>
  inject(KC_SECTIONS_CONFIG).hasUnsavedInput?.() ? inject(KcLeaveQuestionService).ask() : true;
