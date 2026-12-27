// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppLinkAppChoice } from './app-link-app-choice.interface';
import { AppLinkClient } from './app-link-client.interface';

export interface AppLinkClientList {
  readonly locked: boolean;
  readonly linked: boolean;
  readonly clients: readonly AppLinkClient[];
  readonly offeredSharedSections: readonly string[];
  readonly offersSignIn: boolean;
  readonly ownProof?: boolean;
  readonly appChoices?: readonly AppLinkAppChoice[];
}
