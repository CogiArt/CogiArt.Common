// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the owner is asked to confirm, as the app's server words it.
 * @param title - The question, plain text
 * @param text - What the owner has to know, plain text
 * @param tag - Goes back with the yes and stands for exactly this content
 */
export interface KcConfirmContent {
  readonly title: string;
  readonly text: string;
  readonly tag: string;
}
