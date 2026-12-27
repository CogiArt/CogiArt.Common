// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AppLinkCodeCreated {
  readonly id: string;
  readonly code: string;
  readonly expiresUtc: string;
  readonly rights?: readonly string[];
  readonly aboutMeApp?: string;
}
