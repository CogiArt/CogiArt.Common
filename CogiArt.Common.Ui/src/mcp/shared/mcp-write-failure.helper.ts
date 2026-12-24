// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused write of the token card into the texts it shows. A 400 is told apart by the fields the API names in the "errors" of
 * its problem details (Label, Scope, Confirmation; only the field name is read, never a text; a missing confirmation is a text for the whole card); a 400 that names neither gets the generic text.
 * 409 means the owner has too many active tokens, or, with the code "access-data-moved", that the sign-in changed
 * meanwhile (the generic text asks to try again), 404 that the token no longer exists, status 0 that the app does not answer, any
 * other status (also 413 and 415) the generic text. A 401 gives no text and marks the session as ended, because the session
 * interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { errorKeyFor, hasProblemDetailsKey, HttpStatus } from '../../core';
import { McpErrorKeys } from './mcp-error-keys.constants';
import { McpWriteResult } from './mcp-write-result.interface';

const LABEL_FIELD = 'Label';
const SCOPE_FIELD = 'Scope';
const CONFIRMATION_FIELD = 'Confirmation';
const ACCESS_DATA_MOVED_CODE = 'access-data-moved';

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: McpErrorKeys.TOO_MANY,
  [HttpStatus.NOT_FOUND]: McpErrorKeys.GONE,
};

export const MCP_WRITE_OK: McpWriteResult = {
  created: null,
  labelErrorKey: null,
  scopeErrorKey: null,
  errorKey: null,
  sessionEnded: false,
};

export function mcpWriteFailure(status: number, body: unknown): McpWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...MCP_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    const labelErrorKey = hasProblemDetailsKey(body, LABEL_FIELD) ? McpErrorKeys.LABEL : null;
    const scopeErrorKey = hasProblemDetailsKey(body, SCOPE_FIELD) ? McpErrorKeys.SCOPE : null;
    if (labelErrorKey !== null || scopeErrorKey !== null) return { ...MCP_WRITE_OK, labelErrorKey, scopeErrorKey };
    if (hasProblemDetailsKey(body, CONFIRMATION_FIELD)) return { ...MCP_WRITE_OK, errorKey: McpErrorKeys.CONFIRMATION };
  }
  const code = (body as { readonly code?: unknown } | null | undefined)?.code;
  if (status === HttpStatus.CONFLICT && code === ACCESS_DATA_MOVED_CODE) return { ...MCP_WRITE_OK, errorKey: errorKeyFor(status, {}) };
  return { ...MCP_WRITE_OK, errorKey: errorKeyFor(status, STATUS_KEYS) };
}
