// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an app suggests for the «About me» card from the owner's own words. It crosses inside one document, is held in memory
 * only and is never stored before the owner saves the card. addressForm and gender carry the card's choice codes.
 * @param gone - The conversation it was to come from no longer exists
 */
export interface KcAboutMeSuggestion {
  readonly callName?: string;
  readonly addressForm?: string;
  readonly gender?: string;
  readonly postalCode?: string;
  readonly homeTown?: string;
  readonly country?: string;
  readonly gone?: boolean;
}
