// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkClientState } from './app-link-client-state.type';

export interface AppLinkClient {
  readonly id: string;
  readonly label: string;
  readonly state: AppLinkClientState;
  readonly createdUtc: string;
  readonly codeExpiresUtc: string | null;
  readonly lastUsedUtc: string | null;
  readonly revokedUtc: string | null;
  readonly revocationDeliverable: boolean;
  readonly sharedSections: readonly string[];
  readonly signIn?: boolean;
  readonly aboutMeApp?: string;
  /** The details this app can get only to replace them; absent when it is listed for none. */
  readonly maskKinds?: readonly string[];
  readonly masks?: boolean;
  /** Details an update added since the owner allowed it; they wait for a new tick. */
  readonly unconfirmedMaskKinds?: readonly string[];
}
