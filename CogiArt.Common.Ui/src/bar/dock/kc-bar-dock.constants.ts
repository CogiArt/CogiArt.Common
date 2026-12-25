// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * DOUBLE_CLICK_GUARD_MS: a double click on the grip that ends two quick drags is not taken for a reset.
 * OVERLAY_SPACE_VARIABLE: the custom property on the dock that says how much room the side of the overlay has.
 * COLLAPSED_MARK: what is stored while the dock is folded.
 * ROW_SELECTOR: the row of the shared bar, which is what is measured and kept inside the main area.
 */
export const KcBarDock = {
  DOUBLE_CLICK_GUARD_MS: 500,
  OVERLAY_SPACE_VARIABLE: '--kcBarDockOverlaySpace',
  COLLAPSED_MARK: 'collapsed',
  ROW_SELECTOR: '.kc-bar-row',
} as const;
