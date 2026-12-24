// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mcpWriteFailure } from './mcp-write-failure.helper';

const problem = (...fields: string[]) => ({ errors: Object.fromEntries(fields.map((field) => [field, ['x']])) });

describe('mcpWriteFailure', () => {
  it('names the label for a 400 about Label and the scope for a 400 about Scope', () => {
    expect(mcpWriteFailure(400, problem('Label'))).toMatchObject({ labelErrorKey: 'mcp-settings.error.label', scopeErrorKey: null, errorKey: null });
    expect(mcpWriteFailure(400, problem('Scope'))).toMatchObject({ labelErrorKey: null, scopeErrorKey: 'mcp-settings.error.scope', errorKey: null });
  });

  it('asks for the confirmation for a 400 about Confirmation', () => {
    expect(mcpWriteFailure(400, problem('Confirmation'))).toMatchObject({ labelErrorKey: null, scopeErrorKey: null, errorKey: 'mcp-settings.error.confirmation' });
  });

  it('gives the generic text for a 400 that names neither field', () => {
    expect(mcpWriteFailure(400, problem('Other'))).toMatchObject({ labelErrorKey: null, scopeErrorKey: null, errorKey: 'errors.generic' });
  });

  it.each([
    [409, 'mcp-settings.error.too-many'],
    [404, 'mcp-settings.error.gone'],
    [413, 'errors.generic'],
    [415, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('maps status %s to %s', (status, key) => {
    expect(mcpWriteFailure(status, null).errorKey).toBe(key);
  });

  it('asks to try again for a 409 that says the access data moved', () => {
    expect(mcpWriteFailure(409, { status: 409, code: 'access-data-moved' }).errorKey).toBe('errors.generic');
  });

  it('gives no text and marks the session as ended for a 401', () => {
    expect(mcpWriteFailure(401, null)).toMatchObject({ sessionEnded: true, errorKey: null });
  });
});
