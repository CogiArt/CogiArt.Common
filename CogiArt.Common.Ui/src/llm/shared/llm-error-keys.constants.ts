// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of the refusals of the LLM routes, per HTTP status of each call.
 */
import { HttpStatus } from '../../core';

export const PROVIDER_UPDATE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'ai-settings.provider.error.invalid',
  [HttpStatus.NOT_FOUND]: 'ai-settings.provider.error.gone',
};

export const PROVIDER_ADD_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'ai-settings.provider.error.add-invalid',
  [HttpStatus.CONFLICT]: 'ai-settings.provider.error.exists',
};

export const PROVIDER_DELETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'ai-settings.provider.error.gone',
  [HttpStatus.CONFLICT]: 'ai-settings.provider.error.is-default',
};

export const PROVIDER_DISCOVER_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: 'ai-settings.provider.error.search-running',
};

export const PROVIDER_ADDRESS_REQUIRED_KEY = 'ai-settings.provider.error.address-required';

export const MODEL_ADD_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'ai-settings.model.error.invalid',
  [HttpStatus.NOT_FOUND]: 'ai-settings.model.error.unknown-provider',
  [HttpStatus.CONFLICT]: 'ai-settings.model.error.exists',
};

export const MODEL_DEFAULT_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'ai-settings.model.error.gone',
  [HttpStatus.CONFLICT]: 'ai-settings.model.error.not-usable',
};

export const MODEL_DELETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'ai-settings.model.error.gone',
  [HttpStatus.CONFLICT]: 'ai-settings.model.error.is-default',
};

export const MODEL_ENABLED_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'ai-settings.model.error.gone',
  [HttpStatus.CONFLICT]: 'ai-settings.model.error.default-cannot-be-off',
};

export const MODEL_SYNC_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: 'ai-settings.model.error.sync-running',
};

export const TASK_MODEL_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'ai-settings.task.error.unknown',
  [HttpStatus.CONFLICT]: 'ai-settings.task.error.not-usable',
};
