// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A change an app may not make inside the frame and asks for in a small window at the address of its server. */
export interface KcFrameConfirm {
  /** 'home' or the name of the app whose server takes the change. */
  readonly at: string;
  readonly kind: string;
  /** What the change is about, as that server names it. */
  readonly ref: string;
}
