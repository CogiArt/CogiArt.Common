// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What the dialogs of providers and models are opened with, on their cards and in the small window. */
export const LLM_DIALOG_KEEPS_INPUT = { staticBackdrop: true, keyboard: false } as const;

export const LlmDialogTitles = {
  PROVIDER_ADD: 'kc-provider-add-title',
  PROVIDER_EDIT: 'kc-provider-edit-title',
  PROVIDER_DISCOVER: 'kc-provider-discover-title',
  MODEL_ADD: 'kc-model-add-title',
  MODEL_SYNC: 'kc-model-sync-title',
} as const;

export const LlmProviderDeleteTexts = {
  titleKey: 'ai-settings.provider.delete-title',
  messageKey: 'ai-settings.provider.delete-message',
  confirmKey: 'ai-settings.provider.delete',
} as const;
