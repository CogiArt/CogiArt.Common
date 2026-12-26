// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One link of a legal page: either out of the app (href, opened in a new tab) or to a page of the app (path).
 * @param labelKey - Translation key of the words; without it the text is shown as it stands
 */
export interface KcLegalLink {
  readonly id?: string;
  readonly labelKey?: string;
  readonly text?: string;
  readonly href?: string;
  readonly path?: string;
}
