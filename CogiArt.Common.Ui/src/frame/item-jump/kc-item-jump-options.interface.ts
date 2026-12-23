// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcItemJumpOptions {
  /** False while nobody is signed in: the entry is then kept until a navigation that happens signed in. Without it, always true. */
  readonly signedIn?: () => boolean;
}
