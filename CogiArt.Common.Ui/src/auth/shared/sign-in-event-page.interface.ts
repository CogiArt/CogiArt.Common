// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One page of the sign-in log, newest first.
 */
import { SignInEvent } from './sign-in-event.interface';

export interface SignInEventPage {
  readonly items: readonly SignInEvent[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}