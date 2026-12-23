// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the query string of the demo page address into the settings of the frame page.
 * @param search - The query string of the address, with or without the leading question mark
 */
import { KcBarRole } from '@cogiart/common/bar';
import {
  FRAME_PAGE,
  FRAME_PAGE_CONCEALED_ON,
  FRAME_PAGE_CONCEALED_PARAM,
  FRAME_PAGE_DEFAULT_ROLE,
  FRAME_PAGE_DEFAULT_THEME,
  FRAME_PAGE_PAGE_PARAM,
  FRAME_PAGE_PANEL_OPEN,
  FRAME_PAGE_PANEL_PARAM,
  FRAME_PAGE_PARTS_ON,
  FRAME_PAGE_PARTS_PARAM,
  FRAME_PAGE_PROBLEM_ON,
  FRAME_PAGE_PROBLEM_PARAM,
  FRAME_PAGE_ROLE_PARAM,
  FRAME_PAGE_THEME_PARAM,
  FRAME_PAGE_THEMES,
} from './frame-page.constants';
import { FramePageParams } from './frame-page-params.interface';

export function parseFramePageParams(search: string): FramePageParams {
  const query = new URLSearchParams(search);
  return {
    active: query.get(FRAME_PAGE_PAGE_PARAM) === FRAME_PAGE,
    theme: FRAME_PAGE_THEMES.find((theme) => theme === query.get(FRAME_PAGE_THEME_PARAM)) ?? FRAME_PAGE_DEFAULT_THEME,
    role: Object.values(KcBarRole).find((role) => role === query.get(FRAME_PAGE_ROLE_PARAM)) ?? FRAME_PAGE_DEFAULT_ROLE,
    parts: query.get(FRAME_PAGE_PARTS_PARAM) === FRAME_PAGE_PARTS_ON,
    panelOpen: query.get(FRAME_PAGE_PANEL_PARAM) === FRAME_PAGE_PANEL_OPEN,
    problem: query.get(FRAME_PAGE_PROBLEM_PARAM) === FRAME_PAGE_PROBLEM_ON,
    concealed: query.get(FRAME_PAGE_CONCEALED_PARAM) === FRAME_PAGE_CONCEALED_ON,
  };
}
