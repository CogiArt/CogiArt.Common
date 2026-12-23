// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A jump to one entry of an app (contract 2 §5).
 * @param KC_SHELL_ITEM_PAGE - The page value of such a jump, next to the settings and the profile
 * @param KC_SHELL_ITEM_PARAM - The parameter of the reserved open address that carries the identifier
 * @param KC_SHELL_ITEM_PATTERN - The only form an identifier of an entry has: a GUID in lower-case hex, 8-4-4-4-12
 */
export const KC_SHELL_ITEM_PAGE = 'item';
export const KC_SHELL_ITEM_PARAM = 'item';
export const KC_SHELL_ITEM_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
