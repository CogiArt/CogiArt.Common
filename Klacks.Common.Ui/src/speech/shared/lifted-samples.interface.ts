// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface LiftedSamples {
  readonly samples: Float32Array<ArrayBuffer>;
  readonly quiet: boolean;
}
