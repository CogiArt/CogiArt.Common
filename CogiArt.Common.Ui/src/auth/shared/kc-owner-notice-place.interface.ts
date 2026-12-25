// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A route of the app where the owner deals with a notice. */
export interface KcOwnerNoticePlace {
  readonly path: string;
  readonly queryParams?: Readonly<Record<string, string>>;
  readonly fragment?: string;
}
