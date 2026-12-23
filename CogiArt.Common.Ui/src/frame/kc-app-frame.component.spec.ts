// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, Type } from '@angular/core';
import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { KcBarRole, KcBarRoleName } from '../bar';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import {
  KC_FRAME_FIXED_PAGE,
  KcAppFrameComponent,
  KcFrameFilterOption,
  KcFrameLink,
  KcFramePage,
  KcIconChatComponent,
  KcIconNotesComponent,
  KcIconTrayComponent,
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
    expect(Array.from(one('.kc-frame-actions').children).map((child) => child.classList[0])).toEqual(['kc-frame-bell', 'kc-frame-sign-out']);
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
});
