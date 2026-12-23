// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** One section of the app's own settings, as the app names it to the frame. */
export interface KcFrameSettingsSection {
  readonly id: string;
  readonly label: string;
  readonly path: string;
  /** Set on the address of the path; the page only scrolls to it when the app's router has anchor scrolling on. */
  readonly fragment?: string;
  /** Name of the symbol the house draws; a general one without it. */
  readonly symbol?: string;
}
