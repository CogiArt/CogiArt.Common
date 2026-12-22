// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { appLinkErrorKey } from './app-link-error-key.helper';

const failure = (status: number, title?: string, headers?: Record<string, string>): HttpErrorResponse =>
  new HttpErrorResponse({ status, error: title === undefined ? null : { title }, headers: new HttpHeaders(headers ?? {}) });

describe('appLinkErrorKey', () => {
  it.each([
    [409, 'appLinkSettingsLocked', 'app-link.error.settings-locked'],
    [409, 'appLinkIsLinked', 'app-link.error.is-linked'],
    [409, 'appLinkAlreadyConnected', 'app-link.error.already-connected'],
    [400, 'appLinkCodeNotValid', 'app-link.error.code-not-valid'],
    [409, 'appLinkCodeRefused', 'app-link.error.code-refused'],
    [502, 'appLinkSourceUnreachable', 'app-link.error.source-unreachable'],
    [502, 'appLinkSourceAnswerNotValid', 'app-link.error.source-answer-not-valid'],
    [409, 'appLinkNotConnected', 'app-link.error.not-connected'],
    [409, 'appLinkPreviewOutdated', 'app-link.error.preview-outdated'],
    [409, 'appLinkBusy', 'app-link.error.busy'],
    [500, 'appLinkApplyFailed', 'app-link.error.apply-failed'],
    [403, 'providerSettingsLocked', 'ai-settings.provider.locked'],
  ])('reads the problem title of a %i answer (%s)', (status, title, key) => {
    expect(appLinkErrorKey(failure(status, title))).toBe(key);
  });

  it('asks to confirm the sign-in when the API wants a fresh one', () => {
    expect(appLinkErrorKey(failure(403, undefined, { 'X-Kc-Fresh-Sign-In': 'required' }))).toBe('auth.error.fresh-sign-in');
  });

  it('gives no text for an ended session and the library texts otherwise', () => {
    expect(appLinkErrorKey(failure(401))).toBeNull();
    expect(appLinkErrorKey(failure(0))).toBe('errors.unreachable');
    expect(appLinkErrorKey(failure(500))).toBe('errors.generic');
    expect(appLinkErrorKey(failure(403, undefined, { 'X-Kc-Restricted': 'recovery' }))).toBe('errors.recovery-restricted');
  });
});
