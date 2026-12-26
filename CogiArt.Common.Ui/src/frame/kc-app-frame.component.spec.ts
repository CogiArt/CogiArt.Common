// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, input, Type, viewChild } from '@angular/core';
import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbConfig } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import { KcSessionRestrictionService } from '../core/session/kc-session-restriction.service';
import { KcBarDockSpaceService } from '../bar/dock/kc-bar-dock-space.service';
import { KcBarRole, KcBarRoleName } from '../bar';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { settle } from '../testing/dom.testing';
import {
  KC_FRAME_FIXED_PAGE,
  KC_FRAME_MAIN_ID,
  KC_FRAME_NOTIFICATIONS_PANEL_ID,
  KcAppFrameComponent,
  KcFrameFilterOption,
  KcFrameLink,
  KcFramePage,
  KcIconChatComponent,
  KcIconNotesComponent,
  KcIconTrayComponent,
  KC_SECTIONS_CONFIG,
} from './index';

const PAGES: readonly KcFramePage[] = [
  { id: 'inbox', path: '/inbox', label: 'Inbox', icon: KcIconNotesComponent },
  { id: 'done', path: '/done', label: 'Done', icon: KcIconTrayComponent },
];
const OPTIONS: readonly KcFrameFilterOption[] = [
  { value: '', label: 'All' },
  { value: 'urgent', label: 'Urgent' },
];
const LINKS: readonly KcFrameLink[] = [
  { id: 'imprint', label: 'Imprint', path: '/imprint' },
  { id: 'source', label: 'Source', href: 'https://example.org/source' },
];

@Component({ selector: 'kc-frame-logo-stub', template: '<b class="own-logo">own</b>' })
class OwnLogoComponent {}

@Component({
  selector: 'kc-frame-host-stub',
  imports: [KcAppFrameComponent],
  template: '<kc-app-frame role="listen" [pages]="pages"><p class="page-content">Body</p></kc-app-frame>',
})
class HostComponent {
  readonly pages = PAGES;
}

@Component({ selector: 'kc-frame-selectable-stub', template: '<b [class.is-selected]="selected()">s</b>' })
class SelectableIconComponent {
  readonly selected = input(false);
}

@Component({
  selector: 'kc-frame-slots-stub',
  imports: [KcAppFrameComponent],
  template: `<ng-template #panel let-close><button type="button" class="own-panel-close" (click)="close()">done</button></ng-template>
    <ng-template #slot><button type="button" class="own-filter">menu</button></ng-template>
    <kc-app-frame role="listen" [pages]="pages" [notificationPanel]="panel" [headerSlot]="slot" />
    <p class="outside">outside</p>`,
})
class SlotsHostComponent {
  readonly pages = PAGES;
  readonly frame = viewChild.required(KcAppFrameComponent);
}

describe('KcAppFrameComponent', () => {
  let fixture: ComponentFixture<KcAppFrameComponent>;
  let host: HTMLElement;

  const configure = (): void => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(['inbox', 'done', 'profile', 'settings', 'me', 'imprint'].map((path) => ({ path, children: [] }))),
        kcTestTranslation(),
      ],
    });
    useEnglish();
  };

  const create = (inputs: Record<string, unknown> = {}): void => {
    configure();
    fixture = TestBed.createComponent(KcAppFrameComponent);
    const all: Record<string, unknown> = { role: KcBarRole.LISTEN, pages: PAGES, ...inputs };
    for (const [name, value] of Object.entries(all)) fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  const set = (name: string, value: unknown): void => {
    fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
  };

  const one = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const all = (selector: string): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>(selector));
  const header = (): string[] => Array.from(one('header').children).map((child) => child.classList[0]);

  afterEach(() => TestBed.resetTestingModule());

  it('orders the header: logo, search, filter, then the actions with the bell and the sign-out last', () => {
    create({ filterOptions: OPTIONS });

    expect(header()).toEqual(['kc-frame-logo', 'kc-frame-search', 'kc-frame-filter', 'kc-frame-actions']);
    expect(Array.from(one('.kc-frame-actions').children).map((child) => child.classList[0])).toEqual(['kc-frame-bell-box', 'kc-frame-sign-out']);
  });

  it('has a header, a navigation, a main area and a footer landmark', () => {
    create();

    expect(all('header')).toHaveLength(1);
    expect(one('nav').getAttribute('aria-label')).toBe('Main navigation');
    expect(all('main')).toHaveLength(1);
    expect(all('footer')).toHaveLength(1);
  });

  it('shows the content of the app inside the main area', () => {
    configure();
    const hostFixture = TestBed.createComponent(HostComponent);
    hostFixture.detectChanges();

    expect((hostFixture.nativeElement as HTMLElement).querySelector('main .page-content')?.textContent).toBe('Body');
  });

  it.each([
    [KcBarRole.LISTEN, 'kc-icon-ear'],
    [KcBarRole.WRITE, 'kc-icon-mouth'],
    [KcBarRole.CONDUCT, 'kc-icon-brain'],
  ])('shows for the %s role its icon as logo and takes its colour class', (role: KcBarRoleName, icon: string) => {
    create({ role });

    expect(host.querySelector('.kc-frame-logo ' + icon)).not.toBeNull();
    expect(one('.kc-frame').classList.contains('kc-bar-role-' + role)).toBe(true);
  });

  it('lets a logo component of the app replace the role icon and names the logo when a label is given', () => {
    create({ logo: OwnLogoComponent as Type<unknown>, logoLabel: 'Sample' });

    expect(host.querySelector('.kc-frame-logo .own-logo')).not.toBeNull();
    expect(host.querySelector('.kc-frame-logo kc-icon-ear')).toBeNull();
    expect(one('.kc-frame-logo').getAttribute('role')).toBe('img');
    expect(one('.kc-frame-logo').getAttribute('aria-label')).toBe('Sample');
  });

  it('leaves a logo without label unnamed', () => {
    create();

    expect(one('.kc-frame-logo').getAttribute('role')).toBeNull();
  });

  it('lists the pages of the app at the top of the rail and always profile and settings at its foot', () => {
    create();

    expect(all('.kc-frame-nav-main a').map((link) => link.getAttribute('aria-label'))).toEqual(['Inbox', 'Done']);
    expect(all('.kc-frame-nav-main a').map((link) => link.getAttribute('href'))).toEqual(['/inbox', '/done']);
    expect(all('.kc-frame-nav-foot a').map((link) => link.getAttribute('aria-label'))).toEqual(['Profile', 'Settings']);
    expect(all('.kc-frame-nav-foot a').map((link) => link.getAttribute('href'))).toEqual(['/profile', '/settings']);
    expect(all('nav a svg')).toHaveLength(4);
    expect(all('.kc-frame-nav-main a').map((link) => link.id)).toEqual(['kc-frame-nav-inbox', 'kc-frame-nav-done']);
    expect(all('.kc-frame-nav-foot a').map((link) => link.id)).toEqual([
      'kc-frame-nav-' + KC_FRAME_FIXED_PAGE.PROFILE.id,
      'kc-frame-nav-' + KC_FRAME_FIXED_PAGE.SETTINGS.id,
    ]);
  });

  it('takes other paths for profile and settings', () => {
    create({ profilePath: '/me' });

    expect(all('.kc-frame-nav-foot a').map((link) => link.getAttribute('href'))).toEqual(['/me', '/settings']);
  });

  it('marks exactly the link of the open page with aria-current, also at the foot', async () => {
    create();
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/done');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(all('[aria-current="page"]').map((link) => link.id)).toEqual(['kc-frame-nav-done']);

    await router.navigateByUrl('/settings');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(all('[aria-current="page"]').map((link) => link.id)).toEqual(['kc-frame-nav-settings']);
  });

  it('shows the search with its placeholder, reports typing and sends on Enter and on the button', () => {
    create({ searchPlaceholder: 'Search things', searchValue: 'ab' });
    const changed: string[] = [];
    const sent: string[] = [];
    fixture.componentInstance.searchValue.subscribe((value) => changed.push(value));
    fixture.componentInstance.searchSubmitted.subscribe((value) => sent.push(value));
    const input = one<HTMLInputElement>('.kc-frame-search input');

    expect(one('.kc-frame-search').getAttribute('role')).toBe('search');
    expect(input.value).toBe('ab');
    expect(input.placeholder).toBe('Search things');
    expect(input.getAttribute('aria-label')).toBe('Search things');
    input.value = 'abc';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    one('.kc-frame-search button').click();

    expect(changed).toEqual(['abc']);
    expect(sent).toEqual(['abc', 'abc']);
  });

  it('does not send while an input method composes', () => {
    create();
    const sent: string[] = [];
    fixture.componentInstance.searchSubmitted.subscribe((value) => sent.push(value));

    one('.kc-frame-search input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true }));

    expect(sent).toEqual([]);
  });

  it('uses the library word when the app gives no placeholder', () => {
    create();

    expect(one<HTMLInputElement>('.kc-frame-search input').placeholder).toBe('Search');
    expect(one('.kc-frame-search button').getAttribute('aria-label')).toBe('Search');
  });

  it('offers the filter options of the app and reports the choice', () => {
    create({ filterOptions: OPTIONS, filterValue: 'urgent', filterLabel: 'Which notes' });
    const chosen: string[] = [];
    fixture.componentInstance.filterValue.subscribe((value) => chosen.push(value));
    const select = one<HTMLSelectElement>('.kc-frame-filter select');

    expect(select.getAttribute('aria-label')).toBe('Which notes');
    expect(Array.from(select.options).map((option) => option.text.trim())).toEqual(['All', 'Urgent']);
    expect(select.value).toBe('urgent');
    select.value = '';
    select.dispatchEvent(new Event('change'));

    expect(chosen).toEqual(['']);
  });

  it('hides search and filter when the app says so, and the filter without options', () => {
    create();
    expect(host.querySelector('.kc-frame-filter')).toBeNull();

    set('filterOptions', OPTIONS);
    set('showSearch', false);
    set('showFilter', false);

    expect(host.querySelector('.kc-frame-search')).toBeNull();
    expect(host.querySelector('.kc-frame-filter')).toBeNull();
    expect(host.querySelector('.kc-frame-bell')).not.toBeNull();
  });

  it('shows the count on the bell, caps it and names it', () => {
    create();
    const bell = (): HTMLButtonElement => one<HTMLButtonElement>('.kc-frame-bell');
    expect(host.querySelector('.kc-frame-badge')).toBeNull();
    expect(bell().getAttribute('aria-label')).toBe('Notifications');

    set('notificationCount', 2);
    expect(one('.kc-frame-badge').textContent?.trim()).toBe('2');
    expect(one('.kc-frame-badge').getAttribute('aria-hidden')).toBe('true');
    expect(bell().getAttribute('aria-label')).toBe('Notifications, 2 new');

    set('notificationCount', 150);
    expect(one('.kc-frame-badge').textContent?.trim()).toBe('99+');
    expect(bell().getAttribute('aria-label')).toBe('Notifications, 150 new');
  });

  it('reports the bell and the sign-out and does nothing else', () => {
    create();
    const events: string[] = [];
    fixture.componentInstance.notificationsSelected.subscribe(() => events.push('bell'));
    fixture.componentInstance.signOutSelected.subscribe(() => events.push('out'));
    const router = TestBed.inject(Router);
    const url = router.url;

    one('.kc-frame-bell').click();
    one('.kc-frame-sign-out').click();

    expect(events).toEqual(['bell', 'out']);
    expect(one('.kc-frame-sign-out').getAttribute('aria-label')).toBe('Sign out');
    expect(router.url).toBe(url);
  });

  it('renders the bell and the profile link only when the app offers them', () => {
    create({ showNotifications: false, showProfile: false, notificationCount: 3 });

    expect(host.querySelector('.kc-frame-bell')).toBeNull();
    expect(host.querySelector('.kc-frame-badge')).toBeNull();
    expect(all('.kc-frame-nav-foot a').map((link) => link.getAttribute('aria-label'))).toEqual(['Settings']);
    expect(one('.kc-frame-sign-out')).not.toBeNull();
  });

  it('disables sign-out while it runs and says it is busy', () => {
    create({ signOutBusy: true });
    const events: string[] = [];
    fixture.componentInstance.signOutSelected.subscribe(() => events.push('out'));
    const button = one<HTMLButtonElement>('.kc-frame-sign-out');

    button.click();

    expect(button.disabled).toBe(true);
    expect(button.getAttribute('aria-busy')).toBe('true');
    expect(events).toEqual([]);
    set('signOutBusy', false);
    expect(button.disabled).toBe(false);
    expect(button.getAttribute('aria-busy')).toBeNull();
  });

  it('keeps the logo a plain picture without a start page', () => {
    create({ logoLabel: 'Sample' });

    expect(host.querySelector('.kc-frame-header a')).toBeNull();
  });

  it('makes the logo a link to the start page, named for assistive technology', () => {
    create({ logoPath: '/inbox', logoLabel: 'Sample' });
    const logo = one<HTMLAnchorElement>('a.kc-frame-logo');

    expect(logo.getAttribute('href')).toBe('/inbox');
    expect(logo.getAttribute('aria-label')).toBe('Sample: start page');
    expect(logo.getAttribute('role')).toBeNull();
    expect(header()[0]).toBe('kc-frame-logo');
    expect(logo.querySelector('kc-icon-ear')).not.toBeNull();
  });

  it('names a logo link without label "Start page"', () => {
    create({ logoPath: '/inbox' });

    expect(one('a.kc-frame-logo').getAttribute('aria-label')).toBe('Start page');
  });

  it('is as high as the dynamic viewport, with the old height as fallback', () => {
    const styles = readFileSync(join(dirname(fileURLToPath(import.meta.url)), 'kc-app-frame.component.scss'), 'utf8');

    expect(styles).toMatch(/height:\s*100vh;\s*height:\s*100dvh;/);
  });

  it('shows the footer links of the app: inside the app as router links, outside in a new tab', () => {
    create({ footerLinks: LINKS });
    const links = all('footer a');

    expect(links.map((link) => link.textContent?.trim())).toEqual(['Imprint', 'Source']);
    expect(links[0].getAttribute('href')).toBe('/imprint');
    expect(links[0].getAttribute('target')).toBeNull();
    expect(links[1].getAttribute('href')).toBe('https://example.org/source');
    expect(links[1].getAttribute('target')).toBe('_blank');
    expect(links[1].getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('speaks German for the fixed parts', () => {
    create();
    TestBed.inject(TranslateService).use('de');
    fixture.detectChanges();

    expect(all('.kc-frame-nav-foot a').map((link) => link.getAttribute('aria-label'))).toEqual(['Profil', 'Einstellungen']);
    expect(one('.kc-frame-sign-out').getAttribute('aria-label')).toBe('Abmelden');
    expect(KcIconChatComponent).toBeDefined();
  });

  describe('own header parts', () => {
    let slots: ComponentFixture<SlotsHostComponent>;
    let root: HTMLElement;
    const events: string[] = [];

    const open = (): void => {
      configure();
      slots = TestBed.createComponent(SlotsHostComponent);
      slots.detectChanges();
      root = slots.nativeElement as HTMLElement;
      document.body.appendChild(root);
      events.length = 0;
      slots.componentInstance.frame().notificationsSelected.subscribe(() => events.push('bell'));
    };
    const element = <T extends HTMLElement>(selector: string): T => root.querySelector(selector) as T;
    const bell = (): HTMLButtonElement => element<HTMLButtonElement>('.kc-frame-bell');
    const panel = (): HTMLElement | null => root.querySelector<HTMLElement>('.kc-frame-bell-panel');
    const click = (selector: string): void => {
      element(selector).click();
      slots.detectChanges();
    };

    afterEach(() => root?.remove());

    it('shows the slot of the app between search and actions', () => {
      open();

      const parts = Array.from(element('header').children).map((child) => child.classList[0]);
      expect(parts).toEqual(['kc-frame-logo', 'kc-frame-search', 'kc-frame-slot', 'kc-frame-actions']);
      expect(element('.kc-frame-slot .own-filter')).not.toBeNull();
    });

    it('opens and closes the panel of the app with the bell and says so', () => {
      open();
      expect(panel()).toBeNull();
      expect(bell().getAttribute('aria-expanded')).toBe('false');
      expect(bell().getAttribute('aria-controls')).toBeNull();

      click('.kc-frame-bell');

      expect(panel()?.id).toBe(KC_FRAME_NOTIFICATIONS_PANEL_ID);
      expect(panel()?.getAttribute('role')).toBe('region');
      expect(panel()?.getAttribute('aria-label')).toBe('Notifications');
      expect(bell().getAttribute('aria-expanded')).toBe('true');
      expect(bell().getAttribute('aria-controls')).toBe(KC_FRAME_NOTIFICATIONS_PANEL_ID);
      expect(events).toEqual(['bell']);
      click('.kc-frame-bell');
      expect(panel()).toBeNull();
    });

    it('closes the panel with Escape and puts the focus from inside it back on the bell', () => {
      open();
      click('.kc-frame-bell');
      element<HTMLButtonElement>('.own-panel-close').focus();

      element('.own-panel-close').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      slots.detectChanges();

      expect(panel()).toBeNull();
      expect(document.activeElement).toBe(bell());
    });

    it('closes on a click outside, not on a click inside, and when the panel asks', () => {
      open();
      click('.kc-frame-bell');
      click('.kc-frame-bell-panel');
      expect(panel()).not.toBeNull();

      click('.outside');
      expect(panel()).toBeNull();

      click('.kc-frame-bell');
      click('.own-panel-close');
      expect(panel()).toBeNull();
    });
  });

  it('keeps the bell a plain button without a panel: no expanded state, nothing opens', () => {
    create();

    one('.kc-frame-bell').click();
    fixture.detectChanges();

    expect(one('.kc-frame-bell').getAttribute('aria-expanded')).toBeNull();
    expect(host.querySelector('.kc-frame-bell-panel')).toBeNull();
    expect(host.querySelector('.kc-frame-slot')).toBeNull();
  });

  it('keeps the tooltip of the bell when it is told it is open but has no panel', () => {
    configure();
    TestBed.inject(NgbConfig).animation = false;
    fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('role', KcBarRole.LISTEN);
    fixture.componentRef.setInput('pages', PAGES);
    fixture.componentRef.setInput('notificationsOpen', true);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;

    one('.kc-frame-bell').dispatchEvent(new FocusEvent('focusin'));
    fixture.detectChanges();

    expect(document.querySelector('ngb-tooltip-window')?.textContent?.trim()).toBe('Notifications');
    one('.kc-frame-bell').dispatchEvent(new FocusEvent('focusout'));
    fixture.detectChanges();
  });

  it('marks the bell while the app reports a problem', () => {
    create();
    expect(one('.kc-frame-bell').classList).not.toContain('kc-frame-bell-problem');

    set('notificationProblem', true);

    expect(one('.kc-frame-bell').classList).toContain('kc-frame-bell-problem');
    expect(one('.kc-frame-bell').getAttribute('aria-label')).toContain('problem');
    set('notificationCount', 2);
    expect(one('.kc-frame-bell').getAttribute('aria-label')).toContain('problem');
  });

  it('gives the main area the id the floating bar takes its bounds from, and room below only when asked', () => {
    create();

    expect(KC_FRAME_MAIN_ID).toBe('main-content');
    expect(one('main').id).toBe(KC_FRAME_MAIN_ID);
    expect(one('main').classList).not.toContain('kc-frame-main-bar-space');
    set('barSpace', true);
    expect(one('main').classList).toContain('kc-frame-main-bar-space');
  });

  it('leaves as much room below as the bar dock says it takes', () => {
    create();
    set('barSpace', true);
    const room = (): string => one('main').style.getPropertyValue('--kcBarDockSpace');
    expect(room()).toBe('');

    TestBed.inject(KcBarDockSpaceService).report(196);
    fixture.detectChanges();
    expect(room()).toBe('196px');

    TestBed.inject(KcBarDockSpaceService).report(null);
    fixture.detectChanges();
    expect(room()).toBe('');
  });

  it('passes "selected" to the icons that take it, following the open page', async () => {
    create({ pages: [{ id: 'inbox', path: '/inbox', label: 'Inbox', icon: SelectableIconComponent }, PAGES[1]] });
    const router = TestBed.inject(Router);
    const marked = (): boolean => host.querySelector('#kc-frame-nav-inbox b')!.classList.contains('is-selected');

    await router.navigateByUrl('/done');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(marked()).toBe(false);

    await router.navigateByUrl('/inbox');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(marked()).toBe(true);
  });

  it('shows the profile picture instead of the icon, and the icon again when it cannot be loaded', async () => {
    create({ profilePicture: '/picture?v=1' });
    const link = (): HTMLElement => one('#kc-frame-nav-profile');
    const image = (): HTMLImageElement | null => link().querySelector('img');

    expect(image()?.getAttribute('src')).toBe('/picture?v=1');
    expect(image()?.getAttribute('alt')).toBe('');
    expect(link().querySelector('kc-icon-user')).toBeNull();

    image()!.dispatchEvent(new Event('error'));
    fixture.detectChanges();
    expect(image()).toBeNull();
    expect(link().querySelector('kc-icon-user')).not.toBeNull();

    set('profilePicture', '/picture?v=2');
    expect(image()?.getAttribute('src')).toBe('/picture?v=2');
  });

  it('limits the search only when the app gives a length', () => {
    create();
    const field = (): HTMLInputElement => one<HTMLInputElement>('.kc-frame-search input');
    expect(field().getAttribute('maxlength')).toBeNull();

    set('searchMaxLength', 100);

    expect(field().getAttribute('maxlength')).toBe('100');
  });

  it.each([
    ['en', 'Search'],
    ['de', 'Suche'],
    ['fr', 'Recherche'],
    ['it', 'Ricerca'],
  ])('names the search region with a noun in %s', (language, name) => {
    create();
    TestBed.inject(TranslateService).use(language);
    fixture.detectChanges();

    expect(one('.kc-frame-search').getAttribute('aria-label')).toBe(name);
  });

  it('shows its tooltips on keyboard focus too, instead of the title attribute', () => {
    configure();
    TestBed.inject(NgbConfig).animation = false;
    fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('role', KcBarRole.LISTEN);
    fixture.componentRef.setInput('pages', PAGES);
    fixture.componentRef.setInput('logoPath', '/inbox');
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
    const shown = (): (string | undefined)[] => Array.from(document.querySelectorAll('ngb-tooltip-window'), (window) => window.textContent?.trim());

    for (const selector of ['#kc-frame-nav-inbox', '#kc-frame-nav-settings', '.kc-frame-bell', '.kc-frame-sign-out']) {
      const target = one(selector);
      expect(target.getAttribute('title'), selector).toBeNull();
      target.dispatchEvent(new FocusEvent('focusin'));
      fixture.detectChanges();
      expect(shown(), selector).toEqual([target.getAttribute('aria-label')!.split(',')[0]]);
      target.dispatchEvent(new FocusEvent('focusout'));
      fixture.detectChanges();
      expect(shown(), selector).toEqual([]);
    }

    one('a.kc-frame-logo').dispatchEvent(new FocusEvent('focusin'));
    fixture.detectChanges();
    expect(shown()).toEqual(['Start page']);
  });

  it('takes the paths of profile and settings from the sections config of the app', () => {
    TestBed.overrideProvider(KC_SECTIONS_CONFIG, { useValue: { paths: { profile: '/me', settings: '/imprint' } } });
    create();

    const links = [...host.querySelectorAll('a[href]')].map((link) => link.getAttribute('href'));
    expect(links).toContain('/me');
    expect(links).toContain('/imprint');
    expect(links).not.toContain('/profile');
    expect(links).not.toContain('/settings');
  });

  describe('concealed search and filter', () => {
    const search = (): HTMLElement | null => host.querySelector('.kc-frame-search');
    const filter = (): HTMLElement | null => host.querySelector('.kc-frame-filter');
    const concealed = (element: HTMLElement | null): boolean =>
      element !== null && element.classList.contains('kc-frame-concealed') && element.hasAttribute('inert');

    it('shows both as usual by default', () => {
      create({ filterOptions: OPTIONS });

      expect(concealed(search())).toBe(false);
      expect(concealed(filter())).toBe(false);
    });

    it('keeps them in place but out of reach when asked', () => {
      create({ filterOptions: OPTIONS, searchHidden: true, filterHidden: true });

      expect(concealed(search())).toBe(true);
      expect(concealed(filter())).toBe(true);
    });

    it('keeps the place of the filter also without options', () => {
      create({ filterHidden: true });

      expect(concealed(filter())).toBe(true);
    });

    it('takes no place for what a page does not have at all', () => {
      create({ showSearch: false, searchHidden: true, showFilter: false, filterHidden: true });

      expect(search()).toBeNull();
      expect(filter()).toBeNull();
    });

    it('hides them by visibility, so the head keeps its size', () => {
      const styles = readFileSync(join(dirname(fileURLToPath(import.meta.url)), 'kc-app-frame.component.scss'), 'utf8');

      expect(styles).toMatch(/\.kc-frame-concealed\s*\{\s*visibility: hidden;\s*\}/);
    });
  });
});

describe('KcAppFrameComponent without a role', () => {
  it('has a neutral stripe and no icon of one of the apps', async () => {
    TestBed.configureTestingModule({ imports: [KcAppFrameComponent], providers: [provideRouter([]), kcTestConfig(), kcTestTranslation()] });
    const fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('pages', []);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelector('.kc-frame')?.classList).toContain('kc-bar-role-neutral');
    expect(host.querySelector('.kc-frame-logo-ring')).toBeNull();
  });
});

describe('KcAppFrameComponent and closing the page', () => {
  it('asks before the page closes while the app says it holds unsaved input', () => {
    let dirty = false;
    TestBed.configureTestingModule({
      providers: [provideRouter([]), kcTestTranslation(), { provide: KC_SECTIONS_CONFIG, useValue: { hasUnsavedInput: () => dirty } }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const asks = (): boolean => !window.dispatchEvent(new Event('beforeunload', { cancelable: true }));
    expect(asks()).toBe(false);

    dirty = true;
    fixture.componentRef.changeDetectorRef.markForCheck();
    TestBed.tick();
    expect(asks()).toBe(true);

    fixture.destroy();
    expect(asks()).toBe(false);
  });
});

describe('KcAppFrameComponent in a restricted session', () => {
  it('says above the page that the session is restricted, and only then', async () => {
    TestBed.configureTestingModule({
      imports: [KcAppFrameComponent],
      providers: [provideRouter([]), kcTestConfig(), kcTestTranslation()],
    });
    const fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('pages', []);
    const host = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(host.querySelector('.kc-frame-restricted')).toBeNull();

    TestBed.inject(KcSessionRestrictionService).set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('.kc-frame-main .kc-frame-restricted')?.textContent?.trim()).toBeTruthy();
  });
});
