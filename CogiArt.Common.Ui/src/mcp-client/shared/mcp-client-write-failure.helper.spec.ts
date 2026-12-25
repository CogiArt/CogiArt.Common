// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus, RECOVERY_RESTRICTED_ERROR_KEY, GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from '../../core';
import { McpClientErrorKeys } from './mcp-client-error-keys.constants';
import { MCP_CLIENT_WRITE_OK, mcpClientWriteFailure } from './mcp-client-write-failure.helper';

describe('mcpClientWriteFailure', () => {
  it.each([
    ['Key', McpClientErrorKeys.KEY],
    ['Name', McpClientErrorKeys.NAME],
    ['BaseUrl', McpClientErrorKeys.BASE_URL],
    ['Token', McpClientErrorKeys.TOKEN],
    ['Policy', McpClientErrorKeys.POLICY],
  ] as const)('names the refused field %s of a 400 by its name only', (field, key) => {
    const result = mcpClientWriteFailure(HttpStatus.BAD_REQUEST, { errors: { [field]: ['any server text'] } });
    expect(result.fieldErrorKeys).toEqual({ [field]: key });
    expect(result.errorKey).toBeNull();
  });

  it('names two refused fields at once and gives the generic text for a 400 without a known field', () => {
    expect(mcpClientWriteFailure(HttpStatus.BAD_REQUEST, { errors: { BaseUrl: ['x'], Token: ['y'] } }).fieldErrorKeys).toEqual({
      BaseUrl: McpClientErrorKeys.BASE_URL,
      Token: McpClientErrorKeys.TOKEN,
    });
    expect(mcpClientWriteFailure(HttpStatus.BAD_REQUEST, { errors: { $: ['x'] } }).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it('tells the two conflicts apart by their title', () => {
    expect(mcpClientWriteFailure(HttpStatus.CONFLICT, { title: 'TooManyConnections' })).toEqual({
      ...MCP_CLIENT_WRITE_OK,
      errorKey: McpClientErrorKeys.TOO_MANY,
    });
    expect(mcpClientWriteFailure(HttpStatus.CONFLICT, { title: 'ToolChangedMeanwhile' })).toEqual({
      ...MCP_CLIENT_WRITE_OK,
      errorKey: McpClientErrorKeys.TOOL_CHANGED,
      toolChanged: true,
    });
    expect(mcpClientWriteFailure(HttpStatus.CONFLICT, null).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it('says that the access data changed for a 409 with that code only', () => {
    const body = { title: 'Conflict', status: 409, code: 'access-data-moved' };
    expect(mcpClientWriteFailure(HttpStatus.CONFLICT, body)).toEqual({ ...MCP_CLIENT_WRITE_OK, errorKey: 'mcp-client.error.access-data-moved' });
    expect(mcpClientWriteFailure(HttpStatus.CONFLICT, { ...body, code: 'other' }).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it('gives the texts for 404, an unreachable app and the recovery restriction', () => {
    expect(mcpClientWriteFailure(HttpStatus.NOT_FOUND, null).errorKey).toBe(McpClientErrorKeys.GONE);
    expect(mcpClientWriteFailure(HttpStatus.UNREACHABLE, null).errorKey).toBe(UNREACHABLE_ERROR_KEY);
    expect(mcpClientWriteFailure(HttpStatus.RECOVERY_RESTRICTED, null)).toEqual({
      ...MCP_CLIENT_WRITE_OK,
      errorKey: RECOVERY_RESTRICTED_ERROR_KEY,
      restricted: true,
    });
  });

  it('asks for a fresh sign-in when the API says so', () => {
    expect(mcpClientWriteFailure(HttpStatus.FORBIDDEN, null, true).errorKey).toBe(McpClientErrorKeys.FRESH_SIGN_IN);
    expect(mcpClientWriteFailure(HttpStatus.FORBIDDEN, null).errorKey).not.toBe(McpClientErrorKeys.FRESH_SIGN_IN);
  });

  it('marks a 401 as an ended session without a text', () => {
    expect(mcpClientWriteFailure(HttpStatus.UNAUTHORIZED, null)).toEqual({ ...MCP_CLIENT_WRITE_OK, sessionEnded: true });
  });
});
