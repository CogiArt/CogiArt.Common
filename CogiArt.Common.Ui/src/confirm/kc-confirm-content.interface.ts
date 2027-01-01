// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the owner is asked to confirm, as the app's server words it.
 * @param title - The question, plain text
 * @param text - What the owner has to know, plain text
 * @param tag - Goes back with the yes and stands for exactly this content
 * @param details - What is technical, plain text, in a field of its own; missing where there is nothing
 * @param detailsOpen - The details are open from the start
 */
export interface KcConfirmContent {
  readonly title: string;
  readonly text: string;
  readonly tag: string;
  readonly details?: string | null;
  readonly detailsOpen?: boolean;
}
