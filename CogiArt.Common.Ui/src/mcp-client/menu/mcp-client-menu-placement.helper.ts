// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Places the actions menu inside the bounds: grows to the left from the right edge of the button ('end') when it fits, else to the
 * right from its left edge ('start'), else on the wider side with the width capped to it; opens below the button unless only above
 * has room. Physical sides, measured in viewport pixels.
 * @param trigger - Box of the menu button
 * @param bounds - Box the menu must stay in (the card within the viewport)
 * @param size - Natural width and height of the open menu
 */
import { McpClientMenuBox } from './mcp-client-menu-box.interface';
import { McpClientMenuPlacement } from './mcp-client-menu-placement.interface';

export function mcpClientMenuPlacement(
  trigger: McpClientMenuBox,
  bounds: McpClientMenuBox,
  size: { readonly width: number; readonly height: number },
): McpClientMenuPlacement {
  const roomLeft = trigger.right - bounds.left;
  const roomRight = bounds.right - trigger.left;
  const vertical = size.height > bounds.bottom - trigger.bottom && size.height <= trigger.top - bounds.top ? 'above' : 'below';
  if (size.width <= roomLeft) return { horizontal: 'end', vertical, maxWidth: null };
  if (size.width <= roomRight) return { horizontal: 'start', vertical, maxWidth: null };
  return roomLeft >= roomRight
    ? { horizontal: 'end', vertical, maxWidth: roomLeft }
    : { horizontal: 'start', vertical, maxWidth: roomRight };
}
