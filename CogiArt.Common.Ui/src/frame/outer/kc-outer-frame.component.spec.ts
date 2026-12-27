// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, TemplateRef, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KcShellBridgeService } from '../../core';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { settle } from '../../testing/dom.testing';
import { KcFrameAction, KcFrameShell } from '../outside/kc-frame-contract';
import { KcOuterFrameComponent } from './kc-outer-frame.component';

@Component({ template: '<ng-template #panel>All apps</ng-template>' })
class BellPanelHost {
  readonly template = viewChild.required<TemplateRef<unknown>>('panel');
}

const SHELL: KcFrameShell = {
  role: 'write',
  title: 'Notes',
  path: '/drafts',
  startPath: '/start',
  pages: [{ id: 'drafts', label: 'Drafts', path: '/drafts', symbol: 'notes' }],
  profilePath: '/profile',
  settingsPath: '/settings',
  footer: [{ id: 'imprint', label: 'Imprint', path: '/imprint' }],
  search: null,
  filter: null,
  bell: null,
  signOut: { busy: false },
};

describe('KcOuterFrameComponent', () => {
  const create = async (apps: number) => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(KcOuterFrameComponent);
    fixture.componentRef.setInput('apps', [{ id: 'notes', title: 'Notes', role: 'write' }, { id: 'talk', title: 'Talk', role: 'listen' }].slice(0, apps));
    fixture.componentRef.setInput('front', 'notes');
    fixture.componentRef.setInput('shell', SHELL);
    await settle(fixture);
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };
  const hrefs = (host: HTMLElement, selector: string): (string | null)[] => [...host.querySelectorAll(selector)].map((link) => link.getAttribute('href'));

  it('draws header, navigation and footer once, with the addresses of the app in front', async () => {
    const { host } = await create(2);
    expect([host.querySelectorAll('header').length, host.querySelectorAll('.kc-frame-nav').length, host.querySelectorAll('footer').length]).toEqual([1, 1, 1]);
    expect(hrefs(host, '.kc-frame-logo')).toEqual(['/notes/start']);
    expect(hrefs(host, '.kc-frame-nav-link')).toEqual(['/notes/drafts', '/notes/profile', '/notes/settings']);
    expect(hrefs(host, 'footer a')).toEqual([]);
  });

  it('starts every footer with the legal links of the frame and takes only the source link of the app', async () => {
    const { fixture, host } = await create(1);
    fixture.componentRef.setInput('legalLinks', [
      { id: 'imprint', label: 'Imprint', href: 'http://localhost:1/imprint' },
      { id: 'privacy', label: 'Privacy', href: 'http://localhost:1/privacy' },
    ]);
    const footer = () => hrefs(host, 'footer a');
    fixture.componentRef.setInput('shell', { ...SHELL, footer: [...SHELL.footer, { id: 'source', label: 'Source', href: 'https://example.org/notes' }] });
    await settle(fixture);
    expect(footer()).toEqual(['http://localhost:1/imprint', 'http://localhost:1/privacy', 'https://example.org/notes']);

    fixture.componentRef.setInput('shell', null);
    await settle(fixture);
    expect(footer()).toEqual(['http://localhost:1/imprint', 'http://localhost:1/privacy']);
  });

  it('keeps head and footer on the settings and profile pages, also with a house', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: '**', children: [] }]), kcTestTranslation()] });
    useEnglish();
    vi.spyOn(TestBed.inject(KcShellBridgeService), 'hasHouse').mockReturnValue(true);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(KcOuterFrameComponent);
    fixture.componentRef.setInput('apps', [{ id: 'notes', title: 'Notes', role: 'write' }, { id: 'talk', title: 'Talk', role: 'listen' }]);
    fixture.componentRef.setInput('front', 'notes');
    fixture.componentRef.setInput('legalLinks', [{ id: 'imprint', label: 'Imprint', path: '/notes/imprint' }]);
    const host = fixture.nativeElement as HTMLElement;
    const show = async (url: string, shell: KcFrameShell, quiet: boolean) => {
      await router.navigateByUrl(url);
      fixture.componentRef.setInput('shell', shell);
      fixture.componentRef.setInput('quietHead', quiet);
      await settle(fixture);
      return {
        parts: ['.kc-app-menu-item', '.kc-frame-bell', '.kc-frame-sign-out', '.kc-frame-search', 'footer a'].map((part) => host.querySelectorAll(part).length),
        badge: host.querySelector('.kc-frame-badge')?.textContent?.trim(),
        concealed: host.querySelector('.kc-frame-search')?.classList.contains('kc-frame-concealed'),
      };
    };
    const overview = await show('/notes/drafts', { ...SHELL, search: { placeholder: '', value: '', hidden: false }, bell: { count: 3, problem: false } }, false);
    expect(overview).toEqual({ parts: [2, 1, 1, 1, 1], badge: '3', concealed: false });

    for (const page of ['settings', 'profile', 'imprint']) {
      expect(await show(`/notes/${page}`, { ...SHELL, path: `/${page}` }, true)).toEqual({ ...overview, concealed: true });
    }
  });

  it('shows the picture it is given in the navigation, and none while signed out', async () => {
    const { fixture, host } = await create(2);
    const picture = () => host.querySelector('.kc-frame-nav-picture')?.getAttribute('src') ?? null;
    fixture.componentRef.setInput('shell', { ...SHELL, profilePicture: '/app.png' });
    await settle(fixture);
    expect(picture()).toBeNull();

    fixture.componentRef.setInput('profilePicture', '/me.png');
    await settle(fixture);
    expect(picture()).toBe('/me.png');

    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(picture()).toBeNull();
  });

  it('keeps the logo of the app in front while signed out, without a sign-out button or a marked place', async () => {
    const { fixture, host } = await create(2);
    await TestBed.inject(Router).navigateByUrl('/');
    fixture.componentRef.setInput('shell', null);
    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);

    expect(host.querySelector('.kc-frame-logo svg')).not.toBeNull();
    expect(host.querySelectorAll('.kc-frame-sign-out, .kc-frame-nav-active, .kc-frame-nav [aria-current], .kc-frame-nav a').length).toBe(0);
    expect(host.querySelectorAll('.kc-frame-nav button:disabled').length).toBe(2);
  });

  it('keeps the room of search and filter while signed out, also of an app never seen', async () => {
    const { fixture, host } = await create(2);
    const room = () => [...host.querySelectorAll('.kc-frame-search, .kc-frame-filter')].map((element) => element.classList.contains('kc-frame-concealed'));
    fixture.componentRef.setInput('front', 'talk');
    fixture.componentRef.setInput('shell', null);
    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(room()).toEqual([true, true]);

    fixture.componentRef.setInput('signedOut', false);
    fixture.componentRef.setInput('shell', { ...SHELL, search: { placeholder: 'Find', value: '', hidden: false } });
    await settle(fixture);
    expect(room()).toEqual([false, true]);

    fixture.componentRef.setInput('shell', null);
    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(room()).toEqual([true, true]);
  });

  it('shows the source link also while the app shows none, and never two', async () => {
    const { fixture, host } = await create(1);
    fixture.componentRef.setInput('sourceLink', { id: 'source', label: 'Source', href: 'https://example.org/frame' });
    fixture.componentRef.setInput('shell', null);
    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(hrefs(host, 'footer a')).toEqual(['https://example.org/frame']);

    fixture.componentRef.setInput('signedOut', false);
    fixture.componentRef.setInput('shell', { ...SHELL, footer: [{ id: 'source', label: 'Source', href: 'https://example.org/notes' }] });
    await settle(fixture);
    expect(hrefs(host, 'footer a')).toEqual(['https://example.org/notes']);
  });

  it('offers a switch only with more than one app', async () => {
    const { host } = await create(1);
    expect(host.querySelectorAll('.kc-app-menu-item, .kc-app-menu-toggle').length).toBe(0);
  });

  it('hands sign out and the chosen app on', async () => {
    const { fixture, host } = await create(2);
    const actions: KcFrameAction[] = [];
    const chosen: string[] = [];
    fixture.componentInstance.action.subscribe((action) => actions.push(action));
    fixture.componentInstance.appSelected.subscribe((id) => chosen.push(id));
    host.querySelector<HTMLButtonElement>('.kc-frame-sign-out')?.click();
    host.querySelectorAll<HTMLButtonElement>('.kc-app-menu-item')[1].click();
    expect(actions).toEqual([{ type: 'signOut' }]);
    expect(chosen).toEqual(['talk']);
  });

  it('draws the bell the surrounding frame gives instead of the bell of the app in front', async () => {
    const { fixture, host } = await create(2);
    const panel = TestBed.createComponent(BellPanelHost);
    panel.detectChanges();
    const button = () => host.querySelector<HTMLButtonElement>('.kc-frame-bell')!;
    fixture.componentRef.setInput('shell', { ...SHELL, bell: { count: 9, problem: true } });
    fixture.componentRef.setInput('bell', { count: 3, incomplete: false, panel: panel.componentInstance.template() });
    await settle(fixture);
    const actions: KcFrameAction[] = [];
    fixture.componentInstance.action.subscribe((action) => actions.push(action));

    expect(host.querySelector('.kc-frame-badge')?.textContent?.trim()).toBe('3');
    expect(button().getAttribute('aria-label')).toBe('Notifications, 3 new');

    button().click();
    await settle(fixture);
    expect(host.querySelector('.kc-frame-bell-panel')?.textContent).toContain('All apps');
    expect(fixture.componentInstance.bellOpen()).toBe(true);
    expect(actions).toEqual([]);

    fixture.componentInstance.bellOpen.set(false);
    await settle(fixture);
    expect(host.querySelector('.kc-frame-bell-panel')).toBeNull();
  });

  it('says in the spoken name that the number is not complete, and shows no bell to nobody signed in', async () => {
    const { fixture, host } = await create(2);
    const label = () => host.querySelector('.kc-frame-bell')?.getAttribute('aria-label') ?? null;
    fixture.componentRef.setInput('bell', { count: 2, incomplete: true, panel: null });
    await settle(fixture);
    expect(label()).toBe('Notifications, at least 2 new, not every app was reached');

    fixture.componentRef.setInput('bell', { count: 0, incomplete: true, panel: null });
    await settle(fixture);
    expect(label()).toBe('Notifications, not every app was reached');

    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(label()).toBeNull();
  });
});
