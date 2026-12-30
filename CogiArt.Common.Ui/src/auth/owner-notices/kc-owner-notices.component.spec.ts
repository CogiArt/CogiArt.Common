// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcSessionRestrictionService } from '../../core';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { settle, textOf } from '../../testing/dom.testing';
import { AuthTestContext, configureAuthTest } from '../shared/auth-test-setup.testing';
import { OWNER_NOTICE_KEYS } from '../shared/owner-notice-keys.constants';
import { OwnerNotice } from '../shared/owner-notice.interface';
import { OwnerNotices } from '../shared/owner-notices.interface';
import { KC_OWNER_NOTICE_PLACES } from '../shared/kc-owner-notice-places.token';
import { KcOwnerNoticePlaces } from '../shared/kc-owner-notice-places.interface';
import { KcOwnerNoticesComponent } from './kc-owner-notices.component';
import { KC_CONFIRM_ARM_MS } from '../../confirm/kc-confirm.constants';
import de from '../i18n/de.json';
import it_ from '../i18n/it.json';
import fr from '../i18n/fr.json';

const URL = '/api/session/notices';
const NOTICE: OwnerNotice = { id: 'a1', kind: 'AppConnected', name: 'Example App', occurredUtc: '2026-12-18T09:00:00Z' };
const NONE: OwnerNotices = { notices: [], further: 0, oldestUtc: null };

describe('KcOwnerNoticesComponent', () => {
  let fixture: ComponentFixture<KcOwnerNoticesComponent>;
  let host: HTMLElement;
  let context: AuthTestContext;
  let http: HttpTestingController;

  const button = (): HTMLButtonElement | null => host.querySelector('button');

  const PLACES: KcOwnerNoticePlaces = {
    linkSource: { path: '/settings', fragment: 'app-link' },
    linkClients: { path: '/settings', queryParams: { section: 'apps' } },
  };

  async function start(answer: OwnerNotices | null, restricted = false, places?: KcOwnerNoticePlaces, inWindow = false): Promise<void> {
    context = configureAuthTest(KcOwnerNoticesComponent, places ? [provideRouter([]), { provide: KC_OWNER_NOTICE_PLACES, useValue: places }] : []);
    http = context.http;
    TestBed.inject(KcSessionRestrictionService).set(restricted);
    fixture = TestBed.createComponent(KcOwnerNoticesComponent);
    fixture.componentRef.setInput('inWindow', inWindow);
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
    expect(text).toContain('disconnect it');
    expect(text).toContain('2');
    expect(text).toContain('Dec 1, 2026');
  });

  it('shows a name that looks like a link or like markup as plain text', async () => {
    const name = 'https://elsewhere.example <a href="https://elsewhere.example">here</a>';
    await start({ ...NONE, notices: [{ ...NOTICE, name }] });

    expect(textOf(host)).toContain(name);
    expect(host.querySelector('a')).toBeNull();
  });

  const COUNTING = Object.keys(OWNER_NOTICE_KEYS).filter((kind) => OWNER_NOTICE_KEYS[kind].whatMore !== undefined);

  it.each([...Object.keys(OWNER_NOTICE_KEYS).filter((kind) => !COUNTING.includes(kind) && kind !== 'ConversationRetentionShortened'), '99', 'constructor'])('has both texts for the kind %s', async (kind) => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind }] });

    expect(textOf(host)).toContain('“Example App”');
    expect(textOf(host)).not.toContain('auth.notices');
    expect(textOf(host.querySelector('.notice'))).toContain('99' === kind || 'constructor' === kind ? 'does not know' : '“Example App”');
  });

  it('says the number of days of a shorter keeping time as a number, not as a quoted name', async () => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind: 'ConversationRetentionShortened', name: '30' }] });

    expect(textOf(host.querySelector('.notice'))).toContain('chosen: 30 days');
  });

  it.each(COUNTING)('says once or how often, never a name, for the kind %s', async (kind) => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind, name: '1' }, { ...NOTICE, id: 'a2', kind, name: '7' }] });

    const [once, often] = [...host.querySelectorAll('.notice')].map((notice) => textOf(notice));
    expect(textOf(host)).not.toContain('auth.notices');
    expect(once).not.toMatch(/\b1\b.*times/);
    expect(often).toContain('7 times');
  });

  it('counts the five kinds about the access and nothing else', () => {
    expect(COUNTING).toEqual(['PasswordChanged', 'AuthenticatorChanged', 'RecoveryCodesRenewed', 'EmergencyLinkCreated', 'EmergencyLinkUsed']);
  });

  it.each(['PasskeyAdded', 'PasskeyRemoved'])('knows the kind %s', (kind) => {
    expect(Object.hasOwn(OWNER_NOTICE_KEYS, kind)).toBe(true);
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

  it('says a notice of today as today with the time, an older one with its date', async () => {
    const now = new Date();
    await start({ ...NONE, notices: [{ ...NOTICE, occurredUtc: now.toISOString() }] });

    const time = new Intl.DateTimeFormat('en', { timeStyle: 'short' }).format(now);
    expect(textOf(host)).toContain(`(today, ${time})`);
    expect(textOf(host)).not.toContain(String(now.getFullYear()));
  });

  it.each([
    ['AppConnected', '/settings?section=apps'],
    ['ConnectedToHouse', '/settings#app-link'],
    ['HouseCredentialsChanged', '/settings#app-link'],
    ['AiAddressChanged', '/settings#app-link'],
  ])('leads from the notice %s straight to the place where it is dealt with', async (kind, address) => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind }] }, false, PLACES);

    expect(host.querySelector('a.place')?.getAttribute('href')).toBe(address);
    expect(button()).not.toBeNull();
  });

  it('offers no way to a place the app does not name, nor for a kind that is dealt with elsewhere', async () => {
    await start({ ...NONE, notices: [NOTICE, { ...NOTICE, id: 'a2', kind: 'HouseUnreachable' }] }, false, { linkSource: PLACES.linkSource });

    expect(host.querySelector('a')).toBeNull();
  });

  it('keeps each notice to one line of text without a visible heading, and never drops one by itself', async () => {
    await start({ ...NONE, notices: [NOTICE] }, false, PLACES);

    expect(host.querySelector('h2')?.classList).toContain('visually-hidden');
    expect(host.querySelectorAll('.notice .text')).toHaveLength(1);
    expect(textOf(host.querySelector('.notice .text'))).toContain('If this was not you');
    expect(button()).not.toBeNull();
  });

  it('puts the way to the place and the button to mark as read side by side in one row below the text', async () => {
    await start({ ...NONE, notices: [NOTICE, { ...NOTICE, id: 'a2' }] }, false, PLACES);

    const rows = host.querySelectorAll('.notice .actions');
    expect(rows).toHaveLength(2);
    expect(rows[0].querySelector('#kc-owner-notices-seen')).toBeNull();
    expect(rows[1].querySelector('a.place')).not.toBeNull();
    expect(rows[1].querySelector('#kc-owner-notices-seen')).not.toBeNull();
  });

  it.each(['AppConnected', 'ConnectedToHouse'])('tells the notice %s as something that happened, not as happening now', async (kind) => {
    await start({ ...NONE, notices: [{ ...NOTICE, kind }] });

    expect(textOf(host)).toContain('was connected');
    expect(textOf(host)).not.toContain('now');
  });

  const inWindow = (answer: OwnerNotices | null, restricted = false): Promise<void> => start(answer, restricted, PLACES, true);
  const seen = (): HTMLButtonElement | null => host.querySelector('#kc-owner-notices-seen');

  it('lists the notices in its own window without ways elsewhere, the button below the list', async () => {
    await inWindow({ notices: [NOTICE, { ...NOTICE, id: 'a2' }], further: 3, oldestUtc: NOTICE.occurredUtc });

    expect(host.querySelector('.kc-notices-window')).not.toBeNull();
    expect(host.querySelector('a')).toBeNull();
    expect(host.querySelectorAll('li.notice')).toHaveLength(2);
    expect(host.querySelector('li #kc-owner-notices-seen')).toBeNull();
    expect(textOf(seen())).toBe('Seen');
    expect(textOf(host)).toContain('3');
  });

  it('takes the button only after a second, and then marks exactly the notices the window showed', () => {
    vi.useFakeTimers();
    try {
      context = configureAuthTest(KcOwnerNoticesComponent, []);
      http = context.http;
      fixture = TestBed.createComponent(KcOwnerNoticesComponent);
      host = fixture.nativeElement as HTMLElement;
      fixture.componentRef.setInput('inWindow', true);
      fixture.detectChanges();
      http.expectOne(URL).flush({ notices: [NOTICE, { ...NOTICE, id: 'a2' }], further: 0, oldestUtc: NOTICE.occurredUtc });
      fixture.detectChanges();
      const marked = vi.fn();
      fixture.componentInstance.marked.subscribe(marked);

      vi.advanceTimersByTime(KC_CONFIRM_ARM_MS - 1);
      fixture.detectChanges();
      expect(seen()?.disabled).toBe(true);
      seen()?.click();
      http.expectNone(`${URL}/seen`);
      vi.advanceTimersByTime(1);
      fixture.detectChanges();
      seen()?.click();

      const request = http.expectOne({ method: 'POST', url: `${URL}/seen` });
      expect(request.request.body).toEqual({ ids: ['a1', 'a2'] });
      request.flush(null);
      http.expectOne(URL).flush(NONE);
      fixture.detectChanges();
      expect(marked).toHaveBeenCalledOnce();
    } finally {
      vi.useRealTimers();
    }
  });

  /** Lays the window out: the top of the button's row and the bottom of each entry, in the order shown. */
  const layOut = (footTop: number, bottoms: number[]): void => {
    vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
      const at = [...host.querySelectorAll('li.notice')].indexOf(this);
      return { top: this.classList.contains('foot') ? footTop : 0, bottom: at < 0 ? 0 : bottoms[at] } as DOMRect;
    });
  };
  const scrolled = async (footTop: number, bottoms: number[]): Promise<void> => {
    layOut(footTop, bottoms);
    document.dispatchEvent(new Event('scroll'));
    await settle(fixture);
  };
  const THREE: OwnerNotices = { notices: [NOTICE, { ...NOTICE, id: 'a2' }, { ...NOTICE, id: 'a3' }], further: 0, oldestUtc: NOTICE.occurredUtc };

  it('takes the button only once every entry shown has been in sight', async () => {
    layOut(100, [40, 90, 140]);
    await inWindow(THREE);
    expect(seen()?.disabled).toBe(true);

    await scrolled(100, [-10, 40, 90]);

    expect(seen()?.disabled).toBe(false);
  });

  it('does not count an entry that was skipped over or still lies under the button', async () => {
    layOut(100, [40, 140, 190]);
    await inWindow(THREE);

    await scrolled(100, [-110, -10, 40]);
    expect(seen()?.disabled).toBe(true);

    await scrolled(100, [-60, 40, 90]);
    expect(seen()?.disabled).toBe(false);
  });

  it('does not let a held key confirm in the window', async () => {
    await inWindow({ ...NONE, notices: [NOTICE] });
    const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true });

    seen()!.dispatchEvent(held);

    expect(held.defaultPrevented).toBe(true);
  });

  it('offers a restricted session no button in the window either', async () => {
    await inWindow({ ...NONE, notices: [NOTICE] }, true);

    expect(textOf(host)).toContain('Example App');
    expect(seen()).toBeNull();
  });

  it('says in the window that nothing is open', async () => {
    await inWindow(NONE);

    expect(textOf(host.querySelector('.kc-notices-window'))).not.toBe('');
    expect(textOf(host)).not.toContain('auth.notices');
    expect(seen()).toBeNull();
  });

  it('says in German where to get the access back after a changed password', () => {
    expect(de['auth.notices.password-changed-act']).toBe('Warst du das nicht, hole dir den Zugang auf dem Server zurück, auf dem die Anmeldung läuft.');
  });

  it('says in Italian where to get the access back without saying access twice', () => {
    expect(it_['auth.notices.password-changed-act']).toBe('Se non sei stato tu, recupera l’accesso dal server che gestisce il login.');
  });

  it.each([
    ['de', de, /Meldung|Hinweis/],
    ['fr', fr, /messages?\b/],
    ['it', it_, /avvis/],
  ])('calls them in %s by the word of the window title everywhere', (_, texts, other) => {
    const said = Object.entries(texts).filter(([key]) => key.startsWith('auth.notices.'));
    expect(said.filter(([, text]) => other.test(text))).toEqual([]);
  });

  it('does not hide that the notices could not be loaded', async () => {
    await start(null);

    expect(textOf(host)).toContain('could not be loaded');
  });

  it('inside a frame has no button and no way of its own, leads to the own page and goes once it was seen there', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    try {
      context = configureAuthTest(KcOwnerNoticesComponent, [
        provideRouter([]),
        { provide: KC_OWNER_NOTICE_PLACES, useValue: PLACES },
        { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100' } },
      ]);
      http = context.http;
      fixture = TestBed.createComponent(KcOwnerNoticesComponent);
      host = fixture.nativeElement as HTMLElement;
      fixture.detectChanges();
      http.expectOne(URL).flush({ ...NONE, notices: [NOTICE] });
      fixture.detectChanges();

      expect(button()).toBeNull();
      expect([...host.querySelectorAll('a')].map((link) => link.getAttribute('href'))).toEqual(['http://localhost:5100/']);

      vi.advanceTimersByTime(0);
      http.expectOne(URL).flush(NONE);
      fixture.detectChanges();
      expect(textOf(host)).toBe('');
    } finally {
      vi.useRealTimers();
    }
  });

  it('inside a frame without that window says where the notice can be marked as read', async () => {
    context = configureAuthTest(KcOwnerNoticesComponent, [provideRouter([]), { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100' } }]);
    http = context.http;
    fixture = TestBed.createComponent(KcOwnerNoticesComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(URL).flush({ ...NONE, notices: [{ ...NOTICE, kind: 'ConnectedToHouse' }] });
    fixture.detectChanges();

    expect(textOf(host.querySelector('.text'))).toContain('on this app’s own page');
  });

  it('inside a frame marks the notices as read in a small window of the server it was given', async () => {
    const confirm = vi.fn(() => Promise.resolve());
    context = configureAuthTest(KcOwnerNoticesComponent, [provideRouter([]), { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100', confirm } }]);
    http = context.http;
    fixture = TestBed.createComponent(KcOwnerNoticesComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentRef.setInput('windowAt', 'home');
    fixture.detectChanges();
    http.expectOne(URL).flush({ ...NONE, notices: [NOTICE] });
    fixture.detectChanges();

    host.querySelector<HTMLButtonElement>('#kc-owner-notices-window')!.click();

    expect(host.querySelectorAll('a')).toHaveLength(0);
    expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'notices', ref: 'new' });
    await Promise.resolve();
    await Promise.resolve();
    http.match(URL).forEach((request) => request.flush(NONE));
  });
  it('calls the button of the bar that opens the window "view", and its advice names both buttons', async () => {
    context = configureAuthTest(KcOwnerNoticesComponent, [provideRouter([]), { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100' } }]);
    http = context.http;
    fixture = TestBed.createComponent(KcOwnerNoticesComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentRef.setInput('windowAt', 'home');
    fixture.detectChanges();
    http.expectOne(URL).flush({ ...NONE, notices: [{ ...NOTICE, kind: 'ConnectedToHouse' }] });
    fixture.detectChanges();

    const button = host.querySelector('#kc-owner-notices-window')!.textContent!.trim();
    expect(['View', 'auth.notices.view']).toContain(button);
    expect(host.querySelector('.text')!.textContent).toMatch(/connected-to-house-act-view|“View” and there “Seen”/);
  });

});
