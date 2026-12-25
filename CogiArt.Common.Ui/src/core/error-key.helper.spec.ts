// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { errorKeyFor } from './error-key.helper';
import { isRecoveryRestricted, statusOf } from './http-status.helper';
import { RECOVERY_RESTRICTED_ERROR_KEY } from './session/restricted-text-keys.helper';

describe('errorKeyFor', () => {
  const keys = { 409: 'setup.error.exists' };

  it('uses the documented key of the status', () => {
    expect(errorKeyFor(409, keys)).toBe('setup.error.exists');
  });

  it('says "not reachable" for status 0', () => {
    expect(errorKeyFor(0, keys)).toBe('errors.unreachable');
  });

  it('falls back to the generic text for an undocumented status', () => {
    expect(errorKeyFor(500, keys)).toBe('errors.generic');
    expect(errorKeyFor(403, keys)).toBe('errors.generic');
    expect(errorKeyFor(413, keys)).toBe('errors.generic');
  });

  it('shows the restricted text for a refusal of the recovery restriction, whatever keys the caller documents', () => {
    const restricted = new HttpErrorResponse({ status: 403, headers: new HttpHeaders({ 'X-Kc-Restricted': 'recovery' }) });

    expect(isRecoveryRestricted(restricted)).toBe(true);
    expect(errorKeyFor(statusOf(restricted), { 403: 'some.forbidden' })).toBe(RECOVERY_RESTRICTED_ERROR_KEY);
    expect(statusOf(new HttpErrorResponse({ status: 403 }))).toBe(403);
    expect(isRecoveryRestricted(new HttpErrorResponse({ status: 401, headers: new HttpHeaders({ 'X-Kc-Restricted': 'recovery' }) }))).toBe(false);
  });
});
