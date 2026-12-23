// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { parseShellMessage } from './parse-shell-message.helper';

const message = (fields: Record<string, unknown>): unknown => ({ kc: 2, ...fields });

describe('parseShellMessage: shared sign-in', () => {
  const request = { type: 'sign-in-request', ref: '3', from: 'write', mode: 'silent', request: 'a-Z_0.9~' };

  it('reads a request, the results and a sign-out', () => {
    expect(parseShellMessage(message(request))).toEqual(request);
    expect(parseShellMessage(message({ type: 'sign-in-result', status: 'done', release: 'abc' }))).toEqual({ type: 'sign-in-result', status: 'done', release: 'abc' });
    expect(parseShellMessage(message({ type: 'sign-in-result', status: 'signed-out' }))).toEqual({ type: 'sign-in-result', status: 'signed-out' });
    expect(parseShellMessage(message({ type: 'sign-in-result', status: 'failed', reason: 'busy' }))).toEqual({ type: 'sign-in-result', status: 'failed', reason: 'busy' });
    expect(parseShellMessage(message({ type: 'signed-out', ref: '4' }))).toEqual({ type: 'signed-out', ref: '4' });
  });

  it('takes a random ref of the shell as it is', () => {
    const ref = 'Zq+9/x=_-.~7f3';

    expect(parseShellMessage(message({ type: 'signed-out', ref }))).toEqual({ type: 'signed-out', ref });
  });

  it('takes values up to their length', () => {
    expect(parseShellMessage(message({ ...request, request: 'a'.repeat(1024) }))).not.toBeNull();
    expect(parseShellMessage(message({ type: 'sign-in-result', status: 'done', release: 'a'.repeat(256) }))).not.toBeNull();
  });

  it.each([
    { ...request, request: 'a'.repeat(1025) },
    { ...request, request: 'a b' },
    { ...request, request: 'a#b' },
    { ...request, request: '' },
    { ...request, mode: 'loud' },
    { ...request, from: 'other' },
    { ...request, ref: '' },
    { ...request, ref: 'a'.repeat(257) },
    { type: 'sign-in-result', status: 'done' },
    { type: 'sign-in-result', status: 'done', release: 'a'.repeat(257) },
    { type: 'sign-in-result', status: 'done', release: 'a/b' },
    { type: 'sign-in-result', status: 'other' },
    { type: 'signed-out' },
  ])('drops %o', (fields) => {
    expect(parseShellMessage(message(fields))).toBeNull();
  });
});
