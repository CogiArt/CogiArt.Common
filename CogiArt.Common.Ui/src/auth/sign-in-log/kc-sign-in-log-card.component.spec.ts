// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import de from '../i18n/de.json';
import en from '../i18n/en.json';
import fr from '../i18n/fr.json';
import it_ from '../i18n/it.json';
import { settle, textOf } from '../../testing/dom.testing';
import { configureAuthTest } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import * as KEYS from '../shared/sign-in-event-keys.constants';
import { SIGN_IN_EVENT_NOTICE_READ_KEYS, SIGN_IN_EVENT_SHORTER_RETENTION_READ_KEY } from '../shared/sign-in-event-keys.constants';
import { SignInEvent } from '../shared/sign-in-event.interface';
import { KcSignInLogCardComponent } from './kc-sign-in-log-card.component';

const EVENT: SignInEvent = {
  occurredUtc: '2026-12-18T09:00:00Z',
  kind: 0,
  outcome: 0,
  method: 1,
  ip: '203.0.113.7',
  devicePlatform: 4,
  deviceBrowser: 3,
  currentSession: true,
};

describe('KcSignInLogCardComponent', () => {
  let fixture: ComponentFixture<KcSignInLogCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const show = async (): Promise<void> => {
    await settle(fixture);
    (host.querySelector('#kc-sign-in-log-show') as HTMLButtonElement).click();
    await settle(fixture);
  };
  const read = () => http.expectOne((request) => request.method === 'POST' && request.urlWithParams === '/api/session/events');

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('reads nothing until asked, unless its window asks at once', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectNone('/api/session/events');
    fixture.destroy();

    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    fixture.componentRef.setInput('atOnce', true);
    await settle(fixture);
    read().flush({ items: [], totalCount: 0 });
  });

  it('goes back to its button without an error text and says so when the proof for reading it is given up', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    const givenUp = vi.fn();
    fixture.componentInstance.givenUp.subscribe(givenUp);
    await show();
    read().flush(null, { status: 401, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(givenUp).toHaveBeenCalledTimes(1);
    expect(host.querySelector('[role="alert"]')).toBeNull();
    expect(host.querySelector('#kc-sign-in-log-show')).not.toBeNull();
  });

  it('names a read notice, a shorter keeping time with its days, and has every such text in the four languages', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({ items: [{ ...EVENT, kind: 10101 }, { ...EVENT, kind: 11030 }], totalCount: 2 });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));
    expect(rows[0]).toContain('Notice: connected with the shared sign-in');
    expect(rows[1]).toContain('Notice: shorter time for keeping conversations chosen (30 days)');
    const keys = [...Object.values(SIGN_IN_EVENT_NOTICE_READ_KEYS), SIGN_IN_EVENT_SHORTER_RETENTION_READ_KEY];
    for (const catalogue of [de, en, fr, it_]) {
      expect(keys.filter((key) => !(catalogue as Record<string, string>)[key])).toEqual([]);
    }
  });

  it('gives every code of its lists a name of its own', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    const lists = KEYS as unknown as Record<string, unknown>;
    const single = Object.keys(KEYS)
      .filter((name) => name.endsWith('_KIND') && `${name.slice(0, -'_KIND'.length)}_KEY` in lists)
      .map((name) => lists[name] as number)
      .filter((code) => code !== KEYS.SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND);
    const codes = [
      ...KEYS.SIGN_IN_EVENT_KIND_KEYS.map((_, code) => code),
      ...single,
      ...Object.keys(SIGN_IN_EVENT_NOTICE_READ_KEYS).map(Number),
      KEYS.SIGN_IN_EVENT_SHORTER_RETENTION_READ_KIND + 5,
    ];
    read().flush({ items: codes.map((kind) => ({ ...EVENT, kind })), totalCount: codes.length });
    await settle(fixture);

    const names = Array.from(host.querySelectorAll('.event-row strong')).map((name) => textOf(name));
    expect(names.length).toBe(codes.length);
    expect(codes.filter((_, row) => names[row] === en['auth.log.kind.other'])).toEqual([]);
  });

  it('lists the rows with kind, outcome, method, device and address, all at once', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({
      items: [EVENT, { ...EVENT, kind: 99, outcome: 1, method: null, ip: null, devicePlatform: 0, deviceBrowser: 0, currentSession: false }],
      totalCount: 2,
    });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));
    expect(rows[0]).toContain('Sign-in');
    expect(rows[0]).toContain('Succeeded');
    expect(rows[0]).toContain('This session');
    expect(rows[0]).toContain('Password and code');
    expect(rows[0]).toContain('Windows · Edge · 203.0.113.7');
    expect(rows[1]).toContain('Other event');
    expect(rows[1]).toContain('Failed');
    expect(rows[1]).toContain('Unknown device');
    expect(host.querySelector('.paging')).toBeNull();
  });

  it('shows a notice row without a result and a device line, and a device or address it carries', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    const bare: SignInEvent = { ...EVENT, method: null, ip: null, devicePlatform: 0, deviceBrowser: 0, currentSession: false };
    read().flush({
      items: [
        { ...bare, kind: 10101 },
        { ...bare, kind: 11030 },
        { ...bare, kind: 10199 },
        { ...bare, kind: 10101, ip: '203.0.113.7', devicePlatform: 4, deviceBrowser: 3 },
        { ...bare, kind: 10101, ip: '203.0.113.7' },
        { ...bare, kind: 10007 },
      ],
      totalCount: 6,
    });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row'));
    const metas = rows.map((row) => Array.from(row.querySelectorAll('.event-meta')).map((meta) => textOf(meta)));
    expect(rows.map((row) => row.querySelector('.event-outcome') !== null)).toEqual([false, false, false, false, false, true]);
    expect(metas.map((meta) => meta.slice(1))).toEqual([
      [],
      [],
      [],
      ['Windows · Edge · 203.0.113.7'],
      ['203.0.113.7'],
      ['Unknown device'],
    ]);
  });

  it.each([
    [true, 'Change your password at the shared sign-in and sign out everywhere there.'],
    [false, 'Change your password.'],
  ])('with signInAtHouse %s says of unknown entries: %s', async (signInAtHouse, advice) => {
    http = configureAuthTest(KcSignInLogCardComponent, [{ provide: SessionStateService, useValue: { state: signal({ signInAtHouse }) } }]).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({ items: [], totalCount: 0 });
    await settle(fixture);

    expect(textOf(host)).toContain(`Entries you do not know? ${advice}`);
  });

  it('shows the events that matter in a list of their own above all entries, with the texts in the four languages', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({ items: [{ ...EVENT, kind: 3 }], totalCount: 300, important: [{ ...EVENT, kind: 17 }, { ...EVENT, kind: 1 }] });
    await settle(fixture);

    const lists = Array.from(host.querySelectorAll('.event-list'));
    expect(lists.map((list) => list.id)).toEqual(['kc-sign-in-log-important', 'kc-sign-in-log-list']);
    expect(Array.from(lists[0].querySelectorAll('.event-row strong')).map((title) => textOf(title))).toEqual(['Passkey added', 'Setup']);
    expect(Array.from(lists[1].querySelectorAll('.event-row strong')).map((title) => textOf(title))).toEqual(['Sign-out']);
    expect(textOf(host)).toContain('Important events');
    expect(textOf(host)).toContain('All entries');
    for (const catalogue of [de, en, fr, it_]) {
      const texts = catalogue as Record<string, string>;
      expect(['auth.log.important.title', 'auth.log.important.hint', 'auth.log.all.title'].filter((key) => !texts[key])).toEqual([]);
    }
  });

  it.each([
    ['names none', {}],
    ['has none', { important: [] }],
  ])('shows one list without headings when the answer %s of the events that matter', async (_, part) => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({ items: [EVENT], totalCount: 1, ...part });
    await settle(fixture);

    expect(Array.from(host.querySelectorAll('.event-list')).map((list) => list.id)).toEqual(['kc-sign-in-log-list']);
    expect(host.querySelector('h4')).toBeNull();
  });

  it('names the taking over of the sign-in', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({
      items: [{ ...EVENT, kind: 10007 }],
      totalCount: 1,
    });
    await settle(fixture);

    expect(textOf(host.querySelector('.event-row') as Element)).toContain('Sign-in taken over');
  });

  it('names the creation and the use of an emergency link', async () => {
    http = configureAuthTest(KcSignInLogCardComponent).http;
    fixture = TestBed.createComponent(KcSignInLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await show();
    read().flush({
      items: [
        { ...EVENT, kind: 10006, method: 5 },
        { ...EVENT, kind: 10005, method: 5 },
      ],
      totalCount: 2,
    });
    await settle(fixture);

    const rows = Array.from(host.querySelectorAll('.event-row')).map((row) => textOf(row));
    expect(rows[0]).toContain('Opened with an emergency link');
    expect(rows[1]).toContain('Emergency link created');
  });
});