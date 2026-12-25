// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { configureAuthTest, SESSION_URL, SIGNED_OUT } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import { KcStepUpFormComponent } from './kc-step-up-form.component';

describe('KcStepUpFormComponent wrong answer', () => {
  let fixture: ComponentFixture<KcStepUpFormComponent>;
  let host: HTMLElement;

  async function refused(needsCode: boolean): Promise<string> {
    const http = configureAuthTest(KcStepUpFormComponent).http;
    TestBed.inject(SessionStateService).load().subscribe();
    http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn' });
    fixture = TestBed.createComponent(KcStepUpFormComponent);
    fixture.componentRef.setInput('needsCode', needsCode);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    typeInto(host.querySelector('input[type="password"]') as HTMLInputElement, 'correct horse battery');
    await settle(fixture);
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    await settle(fixture);
    http.expectOne((request) => request.method === 'POST').flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);
    return textOf(host.querySelector('[role="alert"]'));
  }

  afterEach(() => TestBed.resetTestingModule());

  it('names the password alone only where there is no second step', async () => {
    expect(await refused(false)).toBe('The sign-in did not work. Check your password.');
  });

  it('does not say what was wrong where there is a code', async () => {
    expect(await refused(true)).toBe('The sign-in did not work. Check the password and the code.');
  });
});
