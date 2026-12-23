// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcUnsavedReport {
  readonly input?: () => boolean;
  readonly once?: () => boolean;
}
