// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A custom property that a stylesheet may use although neither the token files nor the stylesheet itself define it: written at
 * runtime by TypeScript or inherited from an ancestor component.
 * @param name - The custom property, with its two leading dashes
 * @param definedIn - The file that writes or defines it (relative to the UI project root); the guard checks that it holds the name
 * @param reason - Why the property is defined outside the token files
 */
export interface ForeignCustomProperty {
  readonly name: string;
  readonly definedIn: string;
  readonly reason: string;
}
