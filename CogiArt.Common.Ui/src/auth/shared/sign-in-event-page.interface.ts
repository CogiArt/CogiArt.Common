// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One page of the sign-in log, newest first. `important` are the newest events that matter, also those older than the rows; an API
 * that does not answer them leaves it out.
 */
import { SignInEvent } from './sign-in-event.interface';

export interface SignInEventPage {
  readonly items: readonly SignInEvent[];
  readonly totalCount: number;
  readonly important?: readonly SignInEvent[];
}