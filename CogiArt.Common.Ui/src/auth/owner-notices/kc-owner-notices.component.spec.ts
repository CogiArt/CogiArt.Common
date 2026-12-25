// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcSessionRestrictionService } from '../../core';
import { settle, textOf } from '../../testing/dom.testing';
import { AuthTestContext, configureAuthTest } from '../shared/auth-test-setup.testing';
import { OWNER_NOTICE_KEYS } from '../shared/owner-notice-keys.constants';
import { OwnerNotice } from '../shared/owner-notice.interface';
import { OwnerNotices } from '../shared/owner-notices.interface';
import { KcOwnerNoticesComponent } from './kc-owner-notices.component';

const URL = '/api/session/notices';
const NOTICE: OwnerNotice = { id: 'a1', kind: 'AppConnected', name: 'Example App', occurredUtc: '2026-12-18T09:00:00Z' };
const NONE: OwnerNotices = { notices: [], further: 0, oldestUtc: null };

describe('KcOwnerNoticesComponent', () => {
  let fixture: ComponentFixture<KcOwnerNoticesComponent>;
  let host: HTMLElement;
  let context: AuthTestContext;
  let http: HttpTestingController;

  const button = (): HTMLButtonElement | null => host.querySelector('button');

  async function start(answer: OwnerNotices | null, restricted = false): Promise<void> {
    context = configureAuthTest(KcOwnerNoticesComponent);
    http = context.http;
    TestBed.inject(KcSessionRestrictionService).set(restricted);
    fixture = TestBed.createComponent(KcOwnerNoticesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    const request = http.expectOne(URL);
    if (answer === null) request.flush(null, { status: 500, statusText: 'Failed' });
    else request.flush(answer);
    await settle(fixture);
  }

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('shows nothing without an open notice', async () => {
    await start(NONE);

    expect(textOf(host)).toBe('');
  });

  it('says what happened, names the app in quotation marks, when and what to do, and the number of older ones', async () => {
    await start({ notices: [NOTICE], further: 2, oldestUtc: '2026-12-01T09:00:00Z' });

    const text = textOf(host);
    expect(text).toContain('“Example App”');
    expect(text).toContain('Dec 18, 2026');
    expect(text).toContain('disconnect the app');
    expect(text).toContain('2');
    expect(text).toContain('Dec 1, 2026');
  });

  it('shows a name that looks like a link or like markup as plain text', async () => {
    const name = 'https://elsewhere.example <a href="https://elsewhere.example">here</a>';
    await start({ ...NONE, notices: [{ ...NOTICE, name }] });

    expect(textOf(host)).toContain(name);
    expect(host.querySelector('a')).toBeNull();
  });

  it.each([...Object.keys(OWNER_NOTICE_KEYS), '99', 'constructor'])('has both texts for the kind %s', async (kind) => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind }] });

    expect(textOf(host)).toContain('“Example App”');
    expect(textOf(host)).not.toContain('auth.notices');
    expect(textOf(host.querySelector('.notice'))).toContain('99' === kind || 'constructor' === kind ? 'does not know' : '“Example App”');
  });

  it('marks exactly the notices on screen as seen and shows the next', async () => {
    await start({ notices: [NOTICE, { ...NOTICE, id: 'a2' }], further: 1, oldestUtc: NOTICE.occurredUtc });
    button()?.click();
    button()?.click();
    const seen = http.expectOne({ method: 'POST', url: `${URL}/seen` });
    expect(seen.request.body).toEqual({ ids: ['a1', 'a2'] });
    seen.flush(null);
    http.expectOne(URL).flush({ ...NONE, notices: [{ ...NOTICE, id: 'a0', name: 'Older App' }] });
    await settle(fixture);

    expect(textOf(host)).toContain('“Older App”');
    expect(textOf(host)).not.toContain('Example App');
  });

  it('keeps the notices and says so when they could not be marked', async () => {
    await start({ ...NONE, notices: [NOTICE] });
    button()?.click();
    http.expectOne(`${URL}/seen`).flush(null, { status: 500, statusText: 'Failed' });
    await settle(fixture);

    expect(context.notifier.error).toHaveBeenCalledWith('errors.generic');
    expect(textOf(host)).toContain('Example App');
    expect(button()?.disabled).toBe(false);
  });

  it('offers a restricted session no button', async () => {
    await start({ ...NONE, notices: [NOTICE] }, true);

    expect(textOf(host)).toContain('Example App');
    expect(button()).toBeNull();
  });

  it('does not hide that the notices could not be loaded', async () => {
    await start(null);

    expect(textOf(host)).toContain('could not be loaded');
  });
});
