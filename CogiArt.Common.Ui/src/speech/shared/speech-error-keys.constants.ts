// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const SpeechErrorKeys = {
  NOT_CONFIGURED: 'speech.error.not-configured',
  BUSY: 'speech.error.busy',
  UNREACHABLE: 'speech.error.unreachable',
  NO_LOCAL_SERVICE: 'speech.status.no-local-service',
  LOCAL_UNREACHABLE: 'speech.error.local-unreachable',
  REFUSED: 'speech.error.refused',
  BAD_ANSWER: 'speech.error.bad-answer',
  TOO_LARGE: 'speech.error.too-large',
  REJECTED: 'speech.error.rejected',
  CLOUD_FAILED: 'speech.error.cloud-failed',
} as const;

export const LocalUnreachableKeys = {
  CHOOSE_MODEL: 'speech.local-unreachable.choose-model',
} as const;

export const SpeechModelKeys = {
  INSTALLING: 'speech.models.installing',
  RETRYING: 'speech.models.retrying',
  NEEDS_ADMIN_KEY: 'speech.models.needs-admin-key',
  REFUSED: 'speech.models.refused',
  MISSING: 'speech.models.missing',
} as const;

export const RecognitionModelKeys = {
  INSTALLING: 'settings.speech.model-loading',
  RETRYING: 'settings.speech.model-retrying',
  NEEDS_ADMIN_KEY: 'settings.speech.model-needs-admin-key',
  REFUSED: 'settings.speech.model-refused',
  MISSING: 'settings.speech.model-missing',
} as const;

export const SpeechSaveErrorKeys = {
  ENGINE: 'speech.save-error.engine',
  MODEL: 'speech.save-error.model',
  VOICE: 'speech.save-error.voice',
  MANAGED: 'speech.save-error.managed',
  INVALID: 'speech.save-error.invalid',
  TOO_LARGE: 'speech.save-error.too-large',
} as const;

export const SpeechStatusKeys = {
  READY: 'speech.status.ready',
  NOT_CONFIGURED: 'speech.status.not-configured',
  UNREACHABLE: 'speech.status.unreachable',
  REFUSED: 'speech.status.refused',
  CLOUD_READY: 'speech.status.cloud-ready',
  CLOUD_KEY_MISSING: 'speech.status.cloud-key-missing',
  PROVIDER_RESTING: 'speech.status.provider-resting',
  PROVIDER_RESTING_CARD: 'speech.status.provider-resting-card',
  PROVIDER_RESTING_CARD_HOUSE: 'speech.status.provider-resting-card-house',
  NO_LOCAL_SERVICE: 'speech.status.no-local-service',
} as const;

export const SpeechConsentKeys = { NEEDED: 'speech.consent.needed', OPEN: 'speech.consent.open' } as const;
