// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Refusals after which the page reloads the list, because another session changed the entry meanwhile.
 */
import { HttpStatus } from '../../core';

export const RELOAD_AFTER_STATUSES: readonly number[] = [HttpStatus.NOT_FOUND, HttpStatus.CONFLICT];
