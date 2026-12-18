// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One row of the sign-in log: when, what (kind), the outcome, the way of the sign-in, the client address, the device and whether it
 * belongs to the current session. Kind, outcome, method and device are numbers of the API's lists.
 */
export interface SignInEvent {
  readonly occurredUtc: string;
  readonly kind: number;
  readonly outcome: number;
  readonly method: number | null;
  readonly ip: string | null;
  readonly devicePlatform: number;
  readonly deviceBrowser: number;
  readonly currentSession: boolean;
}