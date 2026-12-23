// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A cloud service of the shared settings the owner has not agreed to in this app. */
export interface SpeechCloudQuestion {
  readonly kind: 'recognition' | 'correction';
  readonly service: string;
}
