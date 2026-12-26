// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcToastKind } from './kc-toast-kind.type';

/** How long a toast stays; null stays until it is closed. */
export const KC_TOAST_DELAY_MS: Readonly<Record<KcToastKind, number | null>> = { message: 3000, hint: 8000, alarm: null };
/** Bootstrap's pairs of ground and text, which hold the AA contrast in the light and the dark theme. */
export const KC_TOAST_CLASSES: Readonly<Record<KcToastKind, string>> = { message: 'text-bg-success', hint: 'text-bg-warning', alarm: 'text-bg-danger' };
export const KC_TOAST_KIND_KEYS: Readonly<Record<KcToastKind, string>> = { message: 'frame.toast-message', hint: 'frame.toast-hint', alarm: 'frame.toast-alarm' };
export const KC_TOAST_MAX_TEXT = 500;
export const KC_TOAST_MAX_ACTION_TEXT = 40;
export const KC_TOAST_MAX_COUNT = 5;
