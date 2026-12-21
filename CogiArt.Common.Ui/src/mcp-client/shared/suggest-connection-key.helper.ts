// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Suggests the short key of a connection from its name: lowercase letters and digits only (accents dropped), starting with a letter, at
 * most McpClientLimits.KEY_MAX_LENGTH characters; empty when the name has no letter.
 * @param name - The owner's name of the connection
 */
import { McpClientLimits } from './mcp-client-limits.constants';

const COMBINING_MARKS = /[\u0300-\u036f]/g;
const NOT_KEY_CHARACTER = /[^a-z0-9]/g;
const LEADING_DIGITS = /^[0-9]+/;
const DECOMPOSED = 'NFD';

export function suggestConnectionKey(name: string): string {
  return name
    .normalize(DECOMPOSED)
    .replace(COMBINING_MARKS, '')
    .toLowerCase()
    .replace(NOT_KEY_CHARACTER, '')
    .replace(LEADING_DIGITS, '')
    .slice(0, McpClientLimits.KEY_MAX_LENGTH);
}
