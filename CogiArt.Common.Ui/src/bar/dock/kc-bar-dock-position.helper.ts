// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The place of the bar dock as an offset in pixels from its default place (bottom centre of the main area).
 * clampBarDockOffset keeps the row fully inside the bounds and rounds to whole pixels; a row larger than the free area keeps its top
 * left corner visible. dockOffsetOf reads the stored text "x,y" (anything else gives the default place), dockOffsetValue is what is
 * stored. shiftBarDockRect moves a rectangle. dockOverlayPlacementOf puts an overlay on the side of the row with more free room.
 * isClientWindowPath names the pages the desktop client shows in windows of its own, where no dock is shown.
 * @param offset - The offset from the default place, in pixels
 * @param base - The rectangle of the row at the default place, in viewport pixels
 * @param bounds - The rectangle the row must stay inside, in viewport pixels
 * @param path - A path of the app, with or without query and fragment
 */
import { KC_SHELL_BAR_PATH, KC_SHELL_PANEL_PATH } from '../../core/shell/kc-shell.constants';
import { KcBarDockOffset } from './kc-bar-dock-offset.interface';
import { KcBarDockOverlayPlacement } from './kc-bar-dock-overlay-placement.interface';
import { KcBarDockRect } from './kc-bar-dock-rect.interface';

export const KC_BAR_DOCK_HOME: KcBarDockOffset = { x: 0, y: 0 };

const STORED_OFFSET = /^(-?\d+),(-?\d+)$/;
const CLIENT_WINDOW_PATHS: readonly string[] = [KC_SHELL_BAR_PATH, KC_SHELL_PANEL_PATH];

const clampAxis = (value: number, low: number, high: number): number => Math.min(Math.max(value, low), Math.max(low, high));

export function clampBarDockOffset(offset: KcBarDockOffset, base: KcBarDockRect, bounds: KcBarDockRect): KcBarDockOffset {
  const x = Number.isFinite(offset.x) ? offset.x : 0;
  const y = Number.isFinite(offset.y) ? offset.y : 0;
  return {
    x: Math.round(clampAxis(x, bounds.left - base.left, bounds.right - base.right)),
    y: Math.round(clampAxis(y, bounds.top - base.top, bounds.bottom - base.bottom)),
  };
}

export function dockOffsetOf(stored: string | null): KcBarDockOffset {
  const match = stored === null ? null : STORED_OFFSET.exec(stored.trim());
  if (match === null) return KC_BAR_DOCK_HOME;
  const offset = { x: Number(match[1]), y: Number(match[2]) };
  return Number.isSafeInteger(offset.x) && Number.isSafeInteger(offset.y) ? offset : KC_BAR_DOCK_HOME;
}

export function dockOffsetValue(offset: KcBarDockOffset): string {
  return `${Math.round(offset.x)},${Math.round(offset.y)}`;
}

export function isBarDockHome(offset: KcBarDockOffset): boolean {
  return offset.x === KC_BAR_DOCK_HOME.x && offset.y === KC_BAR_DOCK_HOME.y;
}

export function shiftBarDockRect(rect: KcBarDockRect, by: KcBarDockOffset): KcBarDockRect {
  return { left: rect.left + by.x, top: rect.top + by.y, right: rect.right + by.x, bottom: rect.bottom + by.y };
}

export function dockOverlayPlacementOf(row: KcBarDockRect, bounds: KcBarDockRect): KcBarDockOverlayPlacement {
  const above = Math.max(0, row.top - bounds.top);
  const below = Math.max(0, bounds.bottom - row.bottom);
  return below > above ? { side: 'below', space: below } : { side: 'above', space: above };
}

export function isClientWindowPath(path: string): boolean {
  const pathname = `/${path.split(/[?#]/)[0].replace(/^\/+|\/+$/g, '')}`;
  return CLIENT_WINDOW_PATHS.includes(pathname);
}
