// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an app suggests for the «About me» card from the owner's own words. It crosses inside one document, is held in memory
 * only and is stored only by the card: when the owner saves there, or at once for the empty fields where save says so. addressForm and gender carry the card's choice codes. hobby and
 * interest are one new row each and are offered only while the card holds no row of that kind.
 * @param save - The owner just clicked the button that saves these values: never set for an address that was merely opened
 * @param gone - The conversation it was to come from no longer exists
 */
export interface KcAboutMeSuggestion {
  readonly callName?: string;
  readonly addressForm?: string;
  readonly gender?: string;
  readonly street?: string;
  readonly postalCode?: string;
  readonly homeTown?: string;
  readonly country?: string;
  readonly occupation?: string;
  readonly hobby?: string;
  readonly interest?: string;
  readonly workPlace?: string;
  readonly save?: boolean;
  readonly gone?: boolean;
}
