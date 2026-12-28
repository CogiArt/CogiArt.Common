// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import { KC_APP_NAME } from '../../core/kc-tokens';
import { KcSessionKindValue } from '../../core/session/kc-session-kind.constants';
import { KcSessionRestrictionService } from '../../core/session/kc-session-restriction.service';
import { KcUnsavedInputService } from '../../core/unsaved-input/kc-unsaved-input.service';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAppFrameComponent } from '../kc-app-frame.component';
import { KcIconNotesComponent } from '../icons/kc-icon-notes.component';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { KC_HELD_ON_APP_SWITCH } from './kc-held-on-app-switch.token';
import { kcAppSwitcherItems } from './kc-app-switcher-items.helper';
import { parseKcAppEntries } from './parse-kc-app-entries.helper';

const ROUTE = '/api/app-link/sign-in/apps';
const PAGES = [{ id: 'letters', path: '/letters', label: 'Letters', icon: KcIconNotesComponent }];
const LISTENER = { name: 'Listener', role: 'listen', origin: 'https://listener.example.com' };
const CONDUCTOR = { name: 'Conductor', role: 'conduct', origin: 'https://conductor.example.com:8443' };
const HOUSE = { name: 'House', role: 'house', origin: 'https://house.example.com' };

describe('the app menu in the app frame', () => {
  let shell: FakeShell;
  let http: HttpTestingController;
  let fixture: ComponentFixture<KcAppFrameComponent>;
  let host: HTMLElement;
  let unsaved = false;
  let held = false;

  const settle = async (): Promise<void> => {
    await new Promise<void>((resolve) => setTimeout(resolve, 20));
    fixture.detectChanges();
  };

  const setup = async ({ hosted = false, kind = KcSessionKindValue.HOUSE as (typeof KcSessionKindValue)[keyof typeof KcSessionKindValue], restricted = false, role = 'write' as string | null } = {}): Promise<void> => {
    shell = fakeShell(hosted ? 2 : null, hosted);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(['letters', 'settings', 'settings-old', 'profile'].map((path) => ({ path, children: [] }))),
        kcTestConfig(),
        kcTestTranslation(),
        { provide: DOCUMENT, useValue: documentWithShell(shell) },
        { provide: KC_SECTIONS_CONFIG, useValue: { hasUnsavedInput: () => unsaved } },
        { provide: KC_HELD_ON_APP_SWITCH, useValue: () => held },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const session = TestBed.inject(KcSessionRestrictionService);
    session.setKind(kind);
    session.set(restricted);
    fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('role', role);
    fixture.componentRef.setInput('logoLabel', 'Writer');
    fixture.componentRef.setInput('pages', PAGES);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await settle();
  };

  const answer = async (apps: readonly unknown[], frame?: string): Promise<void> => {
    http.expectOne({ method: 'GET', url: ROUTE }).flush({ apps, frame });
    await settle();
  };

  const switcher = (): HTMLElement | null => host.querySelector('kc-app-menu');
  const signs = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.kc-app-menu-item'));
  const labels = (): (string | null)[] => signs().map((sign) => sign.getAttribute('aria-label'));
  const link = (name: string): HTMLAnchorElement =>
    signs().find((sign) => sign.getAttribute('aria-label')?.includes(name)) as HTMLAnchorElement;
  const dialogs = (): Element[] => Array.from(document.querySelectorAll('kc-confirm-dialog'));
  const press = async (selector: string): Promise<void> => {
    (
      await vi.waitFor(() => {
        const button = dialogs()[0]?.querySelector<HTMLButtonElement>(selector);
        expect(button).toBeTruthy();
        return button as HTMLButtonElement;
      })
    ).click();
    await settle();
  };

  beforeEach(() => (unsaved = held = false));
  afterEach(async () => {
    TestBed.inject(NgbModal).dismissAll();
    await settle();
    TestBed.resetTestingModule();
  });

  it('shows the apps in the same order everywhere right after the logo, the own one marked and the house last', async () => {
    await setup();
    await answer([CONDUCTOR, HOUSE, LISTENER]);

    expect(labels()).toEqual(['Open Listener', 'Writer, this app', 'Open Conductor', 'Shared settings (House)']);
    expect(signs().map((sign) => sign.tagName)).toEqual(['A', 'BUTTON', 'A', 'A']);
    expect(signs().map((sign) => sign.querySelector('svg')?.parentElement?.tagName.toLowerCase())).toEqual([
      'kc-icon-ear',
      'kc-icon-mouth',
      'kc-icon-brain',
      'kc-icon-setting',
    ]);
    expect(host.querySelector('header')?.children[1]).toBe(switcher());
    expect(switcher()?.querySelector('[role=menu]')?.getAttribute('aria-label')).toBe('Apps');
  });

  it.each([
    ['de', 'Listener öffnen'],
    ['fr', 'Ouvrir Listener'],
    ['it', 'Apri Listener'],
  ])('names the apps in %s', async (language, label) => {
    await setup();
    await answer([LISTENER]);
    TestBed.inject(TranslateService).use(language);
    await settle();

    expect(labels()[0]).toBe(label);
  });

  it('asks nothing and shows nothing inside the client shell', async () => {
    await setup({ hosted: true });

    http.expectNone(ROUTE);
    expect(switcher()).toBeNull();
  });

  it.each([
    ['an own sign-in', KcSessionKindValue.OWN, false],
    ['an emergency link', KcSessionKindValue.EMERGENCY_LINK, true],
    ['a recovery code at the house', KcSessionKindValue.HOUSE, true],
  ])('asks nothing and shows nothing in a session of %s', async (_name, kind, restricted) => {
    await setup({ kind, restricted });

    http.expectNone(ROUTE);
    expect(switcher()).toBeNull();
  });

  it('disappears when the session becomes restricted', async () => {
    await setup();
    await answer([LISTENER]);
    TestBed.inject(KcSessionRestrictionService).set(true);
    await settle();

    expect(switcher()).toBeNull();
  });

  it.each([
    ['nothing', []],
    ['the house alone', [HOUSE]],
    ['an app on http', [{ ...LISTENER, origin: 'http://listener.example.com' }, HOUSE]],
    ['an app on http of this computer', [{ ...LISTENER, origin: 'http://127.0.0.1:5000' }]],
  ])('shows nothing below two apps: %s', async (_name, apps) => {
    await setup();
    await answer(apps);

    expect(switcher()).toBeNull();
    expect(Array.from(host.querySelectorAll('header > *')).map((child) => child.classList[0])).toEqual([
      'kc-frame-logo',
      'kc-frame-search',
      'kc-frame-actions',
    ]);
  });

  it.each([404, 401, 403, 429, 500])('shows nothing and says nothing when the server answers %i', async (status) => {
    await setup();
    http.expectOne(ROUTE).flush(null, { status, statusText: 'no' });
    await settle();

    expect(switcher()).toBeNull();
    expect(host.querySelector('[role=alert]')).toBeNull();
  });

  it('shows an app of an unknown or missing role with its first letter and never uses the role as a class', async () => {
    await setup();
    await answer([
      { name: 'zeta <b>x</b>', role: 'evil" onclick="x', origin: 'https://zeta.example.com' },
      { name: '😀 smile', origin: 'https://smile.example.com' },
      { name: 'proto', role: '__proto__', origin: 'https://proto.example.com' },
      { name: 'ctor', role: 'constructor', origin: 'https://ctor.example.com' },
    ]);

    expect(signs().map((sign) => sign.querySelector('.kc-app-menu-letter')?.textContent ?? null).sort()).toEqual(['C', 'P', 'Z', '😀', null].sort());
    expect(link('zeta').getAttribute('aria-label')).toBe('Open zeta <b>x</b>');
    expect(switcher()?.querySelector('b')).toBeNull();
    expect(link('zeta').className).not.toContain('evil');
    expect(link('zeta').hasAttribute('onclick')).toBe(false);
  });

  it('draws the frame of an app without a role with its own letter', async () => {
    await setup({ role: null });
    await answer([LISTENER]);

    expect(host.querySelector('.kc-app-menu-current .kc-app-menu-letter')?.textContent?.trim()).toBe('W');
  });

  it('opens at the logo with a right click and at the arrow, and gives the focus back on Escape', async () => {
    await setup();
    fixture.componentRef.setInput('logoPath', '/letters');
    await answer([LISTENER]);
    document.body.append(host);
    const logo = host.querySelector<HTMLAnchorElement>('a.kc-frame-logo')!;
    const arrow = host.querySelector<HTMLButtonElement>('.kc-app-menu-toggle')!;
    const press = (key: string): boolean => document.activeElement!.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
    const rightClick = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
    logo.focus();
    logo.dispatchEvent(rightClick);
    await settle();

    expect(rightClick.defaultPrevented).toBe(true);
    expect(arrow.getAttribute('aria-expanded')).toBe('true');
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Writer, this app');
    press('Home');
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Open Listener');
    press('Escape');
    await settle();
    expect(arrow.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(logo);

    arrow.click();
    await settle();
    expect(arrow.getAttribute('aria-expanded')).toBe('true');
    press('Escape');
    await settle();
    expect(document.activeElement).toBe(arrow);
    host.remove();
  });

  it('leaves the right click on the logo to the browser with one app only', async () => {
    await setup();
    fixture.componentRef.setInput('logoPath', '/letters');
    await answer([HOUSE]);
    const rightClick = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
    host.querySelector('a.kc-frame-logo')!.dispatchEvent(rightClick);

    expect(rightClick.defaultPrevented).toBe(false);
    expect(host.querySelector('.kc-app-menu-toggle')).toBeNull();
  });

  it('opens another app at its start in the same tab', async () => {
    await setup();
    await answer([LISTENER, HOUSE]);

    expect(link('Listener').getAttribute('href')).toBe('https://listener.example.com/');
    expect(link('Listener').hasAttribute('target')).toBe(false);
    link('Listener').click();
    await settle();

    expect(shell.navigations).toEqual(['https://listener.example.com/']);
  });

  it('opens it at its settings from the settings, and the house always there', async () => {
    await setup();
    await answer([LISTENER, HOUSE]);
    link('House').click();
    await settle();
    await TestBed.inject(Router).navigateByUrl('/settings?tab=1#speech');
    await settle();
    link('Listener').click();
    await settle();
    await TestBed.inject(Router).navigateByUrl('/settings-old');
    await settle();

    expect(shell.navigations).toEqual(['https://house.example.com/settings', 'https://listener.example.com/settings']);
    expect(link('Listener').getAttribute('href')).toBe('https://listener.example.com/');
  });

  it('asks before unsaved input is lost, stays when the owner cancels and asks once when they agree', async () => {
    await setup();
    await answer([LISTENER]);
    unsaved = true;
    link('Listener').click();
    await press('.cancel-btn');
    expect(shell.navigations).toEqual([]);

    link('Listener').click();
    await press('.btn-danger');

    expect(shell.navigations).toEqual(['https://listener.example.com/']);
    expect(shell.asked).toEqual([]);
  });

  it('asks about what the app holds beyond its pages', async () => {
    await setup();
    await answer([LISTENER]);
    held = true;
    link('Listener').click();
    await press('.cancel-btn');
    expect(shell.navigations).toEqual([]);

    held = false;
    link('Listener').click();
    await settle();
    expect(shell.navigations).toEqual(['https://listener.example.com/']);
  });

  it('says that a value shown once would be gone', async () => {
    await setup();
    await answer([LISTENER]);
    TestBed.inject(KcUnsavedInputService).register({ once: () => true });
    link('Listener').click();

    await vi.waitFor(() => expect(dialogs()[0]?.textContent).toContain('cannot be shown again'));
    await press('.cancel-btn');
    expect(shell.navigations).toEqual([]);
  });

  it('leaves a click with a modifier key to the browser', async () => {
    await setup();
    await answer([LISTENER]);
    const click = new MouseEvent('click', { bubbles: true, cancelable: true, ctrlKey: true });
    let prevented = true;
    host.addEventListener('click', (event) => {
      prevented = event.defaultPrevented;
      event.preventDefault();
    });
    link('Listener').dispatchEvent(click);
    await settle();

    expect(prevented).toBe(false);
    expect(shell.navigations).toEqual([]);
  });

  describe('gear and picture of an app whose shared pages are in the house', () => {
    const foot = (id: string): HTMLAnchorElement => host.querySelector<HTMLAnchorElement>(`#kc-frame-nav-${id}`)!;
    const hrefs = (): (string | null)[] => ['profile', 'settings'].map((id) => foot(id).getAttribute('href'));
    const OWN = ['/profile', '/settings'];
    const share = async (sharedInHouse = true): Promise<void> => {
      fixture.componentRef.setInput('sharedInHouse', sharedInHouse);
      await settle();
    };

    it('lead to the house, also with one app only, and ask about unsaved input first', async () => {
      await setup();
      await share();
      expect(hrefs()).toEqual(OWN);
      await answer([HOUSE]);

      expect(hrefs()).toEqual(['https://house.example.com/profile', 'https://house.example.com/settings']);
      unsaved = true;
      foot('settings').click();
      await press('.cancel-btn');
      expect(shell.navigations).toEqual([]);
      unsaved = false;
      foot('settings').click();
      await settle();
      foot('profile').click();
      await settle();
      expect(shell.navigations).toEqual(['https://house.example.com/settings', 'https://house.example.com/profile']);
    });

    it('lead to the frame’s page of this app where a frame is around the apps', async () => {
      await setup();
      await share();
      await answer([HOUSE], 'https://frame.example.com');

      const own = TestBed.inject(KC_APP_NAME).toLowerCase();
      expect(hrefs()).toEqual([`https://frame.example.com/${own}/profile`, `https://frame.example.com/${own}/settings`]);
      foot('settings').click();
      await settle();
      expect(shell.navigations).toEqual([`https://frame.example.com/${own}/settings`]);
    });

    it.each(['http://frame.example.com', 'https://frame.example.com/path', 'javascript:alert(1)'])('keep the house for a frame like %s', async (frame) => {
      await setup();
      await share();
      await answer([HOUSE], frame);

      expect(hrefs()).toEqual(['https://house.example.com/profile', 'https://house.example.com/settings']);
    });

    it('mark the own page the browser shows', async () => {
      await setup();
      await share();
      await answer([HOUSE]);
      await TestBed.inject(Router).navigateByUrl('/settings#speech');
      await settle();

      expect(['profile', 'settings'].map((id) => foot(id).getAttribute('aria-current'))).toEqual([null, 'page']);
    });

    it.each([
      ['no house is named', true, [LISTENER]],
      ['the house is on http of another computer', true, [LISTENER, { ...HOUSE, origin: 'http://house.example.com' }]],
      ['the app keeps its own pages', false, [LISTENER, HOUSE]],
    ])('stay at the own pages when %s', async (_name, shared, apps) => {
      await setup();
      await share(shared);
      await answer(apps);

      expect(hrefs()).toEqual(OWN);
    });

    it('go back to the own pages when the session becomes restricted', async () => {
      await setup();
      await share();
      await answer([HOUSE]);
      TestBed.inject(KcSessionRestrictionService).set(true);
      await settle();

      expect(hrefs()).toEqual(OWN);
    });

    it.each([
      ['an own sign-in', { kind: KcSessionKindValue.OWN }],
      ['an emergency link', { kind: KcSessionKindValue.EMERGENCY_LINK, restricted: true }],
    ])('stay at the own pages in a session of %s', async (_name, session) => {
      await setup(session);
      await share();

      http.expectNone(ROUTE);
      expect(hrefs()).toEqual(OWN);
    });
  });
});

describe('parseKcAppEntries', () => {
  it.each([
    'http://a.example.com',
    'http://localhost:5000',
    'https://a.example.com/',
    'https://a.example.com/path',
    'https://user:word@a.example.com',
    'https://a.example.com?x=1',
    'https://a.example.com#x',
    'https://A.example.com',
    'https://a.example.com:443',
    'javascript:alert(1)',
    'data:text/html,x',
    '//a.example.com',
    '',
    null,
    5,
  ])('leaves out an entry with the origin %s', (origin) => {
    expect(parseKcAppEntries({ apps: [{ name: 'A', role: 'write', origin }] })).toEqual([]);
  });

  it.each([null, undefined, 'text', [], {}, { apps: null }, { apps: 'x' }, { apps: [null, 1, {}, { name: ' ', origin: LISTENER.origin }] }])(
    'reads nothing from %j',
    (answer) => {
      expect(parseKcAppEntries(answer)).toEqual([]);
    },
  );

  it('takes http to this computer only while the house itself runs that way', () => {
    const local = { name: 'Local', role: 'write', origin: 'http://127.0.0.1:5100' };
    const remote = { name: 'Remote', role: 'listen', origin: 'http://listener.example.com' };
    const localHouse = { name: 'House', role: 'house', origin: 'http://127.0.0.1:5000' };

    expect(parseKcAppEntries({ apps: [local, remote, localHouse] })).toEqual([local, localHouse]);
    expect(parseKcAppEntries({ apps: [local, remote, HOUSE] })).toEqual([HOUSE]);
    expect(parseKcAppEntries({ apps: [local, { ...localHouse, origin: 'http://house.example.com' }] })).toEqual([]);
  });

  it('keeps an entry without a role', () => {
    expect(parseKcAppEntries({ apps: [{ name: ' A ', role: 3, origin: CONDUCTOR.origin }] })).toEqual([
      { name: 'A', role: null, origin: CONDUCTOR.origin },
    ]);
  });
});

describe('kcAppSwitcherItems', () => {
  it('does not fail for an app without a name', () => {
    expect(kcAppSwitcherItems({ name: '', role: null }, [], false)[0].letter).toBe('?');
  });
});
