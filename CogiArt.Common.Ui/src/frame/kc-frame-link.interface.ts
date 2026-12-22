// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A footer link: `path` is a route of the app, `href` an outside address that opens in a new tab; give one of the two. */
export interface KcFrameLink {
  readonly id: string;
  readonly label: string;
  readonly path?: string;
  readonly href?: string;
}
