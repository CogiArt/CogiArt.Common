// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_DIALOG_OPENER } from '../../core/dialog';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcOwnProofInterceptor } from '../../auth/own-proof/kc-own-proof.interceptor';
import { DataAppLinkService } from './data-app-link.service';

const CODES_URL = '/api/app-link/codes';

describe('the app chosen for a new code', () => {
  it('is the one the confirmation names and the one the proven request carries', async () => {
    let asked: { action: { text: string; target: string } } | null = null;
    const open = (_: unknown, options: { configure: (dialog: unknown) => void }) => {
      options.configure({ configure: (question: { action: { text: string; target: string } }) => (asked = question) });
      return { result: Promise.resolve({ password: 'invented', code: '123456' }), dismiss: () => undefined };
    };
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig(),
        provideHttpClient(withInterceptors([kcOwnProofInterceptor])),
        provideHttpClientTesting(),
        { provide: KC_DIALOG_OPENER, useValue: { open } },
      ],
    });
    const http = TestBed.inject(HttpTestingController);

    TestBed.inject(DataAppLinkService).createCode(['ai-providers'], false, 'planner-app', 'Planner').subscribe();
    const first = http.expectOne(CODES_URL);
    first.flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await new Promise((resolve) => setTimeout(resolve));
    const proven = http.expectOne(CODES_URL);

    expect(asked!.action).toMatchObject({ text: 'auth.proof.action.app-code-about-me', target: 'Planner' });
    expect(proven.request.headers.has('Authorization')).toBe(true);
    expect(proven.request.body).toEqual(first.request.body);
    expect(proven.request.body).toMatchObject({ appKind: 'planner-app' });
  });
});
