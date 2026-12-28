// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { KcAboutMeSuggestion } from './kc-about-me-suggestion.interface';
import { KcFrameMount } from './kc-frame-contract';

export interface KcFrameHost {
  register(mount: KcFrameMount): void;
  /** Only where the frame takes a suggestion for the «About me» card; the app that registered through this object is the sender. False where it is not taken. */
  suggestAboutMe?(suggestion: KcAboutMeSuggestion): boolean;
}
