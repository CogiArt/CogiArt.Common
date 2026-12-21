// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface HoldToTalkCallbacks {
  readonly start: () => void;
  readonly end: () => void;
  readonly cancel: () => void;
  readonly restored: (text: string) => void;
  readonly beforeSpace?: () => void;
}
