// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * When KcPageUpdateService looks for a new version, and what on a page counts as work that loading it again would lose.
 */

export const KC_PAGE_UPDATE_INTERVAL_MS = 5 * 60 * 1000;
export const KC_PAGE_UPDATE_QUIET_MS = 10 * 1000;
export const KC_PAGE_UPDATE_TRIED_KEY = 'kc-page-update-tried';
export const KC_PAGE_UPDATE_FETCH_OPTIONS: RequestInit = { cache: 'no-cache' };
/** The methods of a request that changes nothing. */
export const KC_PAGE_READING_METHODS: ReadonlySet<string> = new Set(['GET', 'HEAD', 'OPTIONS']);
export const KC_MAIN_SCRIPT_PATTERN = /\/main(-[A-Za-z0-9_-]+)?\.js$/;
export const KC_SCRIPT_SELECTOR = 'script[src]';
export const KC_PAGE_FIELD_SELECTOR = 'input, textarea, select';
export const KC_PAGE_BAR_FIELD_SELECTOR = '.kc-bar-field';
export const KC_PAGE_UNTYPED_INPUT_TYPES: ReadonlySet<string> = new Set(['hidden', 'checkbox', 'radio', 'button', 'submit', 'reset', 'image', 'range', 'color']);
export const KC_PAGE_EDITABLE_SELECTOR = '[contenteditable]:not([contenteditable="false"])';
export const KC_PAGE_DIALOG_SELECTOR = 'dialog[open], [role="dialog"], [role="alertdialog"], [aria-modal="true"], .modal.show';
export const KC_PAGE_CLOSED_SELECTOR = '[hidden]';
export const KC_PAGE_SEGMENT_SELECTOR = '[kcbarsegments] > *';
export const KC_PAGE_AWAITING_SELECTOR = '[data-kc-awaiting-answer]';
export const KC_PAGE_DIRTY_CLASS = 'ng-dirty';
export const KC_PAGE_PRISTINE_CLASS = 'ng-pristine';
