// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AppLinkRestingProvider {
  readonly providerId: string;
  readonly name: string;
  /** Scheme, host and port it points to now. */
  readonly host: string;
}
