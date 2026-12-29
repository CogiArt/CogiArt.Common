// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The steps of the provider and model cards that can be done in a window of their own at the server's address, and the
 * reference of a step that is about nothing stored yet.
 */
export const KcLlmWindowSteps = {
  PROVIDER_ADD: 'provider-add',
  PROVIDER_EDIT: 'provider-edit',
  PROVIDER_DELETE: 'provider-delete',
  MODEL_ADD: 'model-add',
  MODEL_SWITCH: 'model-switch',
  MODEL_DEFAULT: 'model-default',
  MODEL_SYNC: 'model-sync',
  MODEL_DELETE: 'model-delete',
} as const;

export const KC_LLM_NEW_REFERENCE = 'new';

/** Before the model of a switch step: what the switch is to do. */
export const KC_LLM_SWITCH_ON = 'on-';
export const KC_LLM_SWITCH_OFF = 'off-';

/** What a reference may look like on the way to the window. */
export const KC_LLM_WINDOW_REFERENCE = /^[A-Za-z0-9_-]{1,128}$/;
