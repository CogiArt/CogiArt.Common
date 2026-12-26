// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The one button of a toast; its click goes back to who showed the toast. */
export interface KcToastAction {
  readonly text: string;
  readonly run: () => void;
}
