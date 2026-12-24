// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused write of the McpClient cards into the texts they show. A 400 is told apart by the fields the API names in the
 * "errors" of its problem details (Key, Name, BaseUrl, Token, Policy; only the field name is read, never a text); a 400 that names none
 * gets the generic text. A 409 is told apart by its problem title: TooManyConnections, or ToolChangedMeanwhile (the tool list must be
 * read again), or by the code "access-data-moved" (the sign-in changed meanwhile, trying again works); another 409 gets the generic text. 404 means the connection or tool no longer exists, the recovery restriction its own
 * text (and marks the result restricted), status 0 that the app does not answer, any other status the generic text. A 401 gives no
 * text and marks the session as ended. A 403 asking for a fresh sign-in (the caller reads the header) gets its own text.
 * @param status - HTTP status as statusOf gives it
 * @param body - The error body the HttpClient gave, of unknown shape
 * @param freshSignInRequired - True when the refusal carried the fresh-sign-in header
 */
import { errorKeyFor, hasProblemDetailsKey, HttpStatus } from '../../core';
import { accessDataMoved } from '../../core/access-data-moved.helper';
import { McpClientErrorKeys } from './mcp-client-error-keys.constants';
import { McpClientField } from './mcp-client-field.type';
import { McpClientWriteResult } from './mcp-client-write-result.interface';

const FIELD_KEYS: Readonly<Record<McpClientField, string>> = {
  Key: McpClientErrorKeys.KEY,
  Name: McpClientErrorKeys.NAME,
  BaseUrl: McpClientErrorKeys.BASE_URL,
  Token: McpClientErrorKeys.TOKEN,
  Policy: McpClientErrorKeys.POLICY,
};

const CONFLICT_KEYS: Readonly<Record<string, string>> = {
  TooManyConnections: McpClientErrorKeys.TOO_MANY,
  ToolChangedMeanwhile: McpClientErrorKeys.TOOL_CHANGED,
};
const TOOL_CHANGED_TITLE = 'ToolChangedMeanwhile';
const TITLE_FIELD = 'title';

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: McpClientErrorKeys.GONE,
};

export const MCP_CLIENT_WRITE_OK: McpClientWriteResult = {
  fieldErrorKeys: {},
  errorKey: null,
  toolChanged: false,
  restricted: false,
  sessionEnded: false,
};

export function mcpClientWriteFailure(status: number, body: unknown, freshSignInRequired = false): McpClientWriteResult {
  if (freshSignInRequired) return { ...MCP_CLIENT_WRITE_OK, errorKey: McpClientErrorKeys.FRESH_SIGN_IN };
  if (status === HttpStatus.UNAUTHORIZED) return { ...MCP_CLIENT_WRITE_OK, sessionEnded: true };
  if (status === HttpStatus.BAD_REQUEST) {
    const fields = (Object.keys(FIELD_KEYS) as McpClientField[]).filter((field) => hasProblemDetailsKey(body, field));
    if (fields.length > 0) {
      return { ...MCP_CLIENT_WRITE_OK, fieldErrorKeys: Object.fromEntries(fields.map((field) => [field, FIELD_KEYS[field]])) };
    }
  }
  if (accessDataMoved(status, body)) return { ...MCP_CLIENT_WRITE_OK, errorKey: McpClientErrorKeys.ACCESS_DATA_MOVED };
  if (status === HttpStatus.CONFLICT) {
    const title = problemTitle(body);
    const key = title === null ? undefined : CONFLICT_KEYS[title];
    if (key !== undefined) return { ...MCP_CLIENT_WRITE_OK, errorKey: key, toolChanged: title === TOOL_CHANGED_TITLE };
  }
  return {
    ...MCP_CLIENT_WRITE_OK,
    errorKey: errorKeyFor(status, STATUS_KEYS),
    restricted: status === HttpStatus.RECOVERY_RESTRICTED,
  };
}

function problemTitle(body: unknown): string | null {
  if (typeof body !== 'object' || body === null || !(TITLE_FIELD in body)) return null;
  const title: unknown = (body as Record<string, unknown>)[TITLE_FIELD];
  return typeof title === 'string' ? title : null;
}
