// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { appLinkErrorKey } from '../../app-link/shared/app-link-error-key.helper';
import { kcHouseFailureKey } from '../../house-return/kc-house-failure.helper';
import { configureHouseReturn } from '../../house-return/house-return.testing';
import { settle } from '../../testing/dom.testing';
import { authFailure } from '../shared/auth-failure.helper';
import { SessionStateService } from '../shared/session-state.service';
import { KcStepUpFormComponent } from './kc-step-up-form.component';

const unreachable = new HttpErrorResponse({ status: 403, headers: new HttpHeaders({ 'X-Kc-Fresh-Sign-In': 'house-unreachable' }) });

describe('the step before a sensitive change of an app that signs in at the house', () => {
  afterEach(() => TestBed.resetTestingModule());

  const create = async (signInAtHouse: boolean): Promise<Element> => {
    const context = configureHouseReturn({ path: '/settings' });
    const fixture = TestBed.createComponent(KcStepUpFormComponent);
    TestBed.inject(SessionStateService).load().subscribe();
    context.http.expectOne('/api/session').flush({ state: 'SignedIn', signInAtHouse });
    fixture.detectChanges();
    context.http.match('/api/app-link/sign-in/source').forEach((call) => call.flush({ name: 'Our house', returnOrigin: null }));
    await settle(fixture);
    return fixture.nativeElement as Element;
  };

  it('asks for no password and leads to the house', async () => {
    const root = await create(true);

    expect(root.querySelector('input')).toBeNull();
    expect(root.querySelector('#kc-house-proof-link')).not.toBeNull();
    expect(root.querySelector('#kc-house-proof-cancel')).toBeNull();
  });

  it('keeps the password step of an app with its own door', async () => {
    const root = await create(false);

    expect(root.querySelector('#kc-step-up-password')).not.toBeNull();
    expect(root.querySelector('kc-house-proof')).toBeNull();
  });

  it('says that the house cannot be reached, and that it gives no proof', () => {
    expect(authFailure(unreachable).errorKey).toBe('auth.error.house-unreachable');
    expect(appLinkErrorKey(unreachable)).toBe('auth.error.house-unreachable');
    expect(kcHouseFailureKey(new HttpErrorResponse({ status: 409, error: { reason: 'no-proof' } }))).toBe('auth.house.no-proof');
  });
});
