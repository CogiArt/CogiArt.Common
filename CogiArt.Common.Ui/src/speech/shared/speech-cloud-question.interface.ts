// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A cloud service of the shared settings, by provider and the host of its stored address; no model. */
export interface SpeechCloudQuestion {
  readonly kind: 'recognition' | 'correction';
  readonly service: string;
  readonly host: string;
}
