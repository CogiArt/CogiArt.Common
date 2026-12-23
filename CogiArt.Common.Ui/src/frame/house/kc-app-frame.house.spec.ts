// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KC_NOTIFIER } from '../../core/kc-tokens';
import { KcShellBridgeService } from '../../core/shell/kc-shell-bridge.service';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcAppFrameComponent } from '../kc-app-frame.component';
import { KcIconNotesComponent } from '../icons/kc-icon-notes.component';
import { KcHouseNavService } from './kc-house-nav.service';

@Component({ template: '' })
class BlankComponent {}

const PAGES = [{ id: 'letters', path: '/letters', label: 'Letters', icon: KcIconNotesComponent, symbol: 'notes' }];
const withHouse = (): FakeShell => fakeShell(2, true, undefined, undefined, undefined, true);

describe('the frame with a house', () => {
  let shell: FakeShell;
  let fixture: ComponentFixture<KcAppFrameComponent>;
  let host: HTMLElement;

  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(500);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
  };
  const setup = async (fake: FakeShell, inputs: Record<string, unknown> = {}): Promise<void> => {
    shell = fake;
    TestBed.configureTestingModule({
      imports: [KcAppFrameComponent],
      providers: [
        kcTestConfig(),
        kcTestTranslation(),
        provideRouter(['letters', 'settings', 'profile'].map((path) => ({ path, component: BlankComponent }))),
        { provide: DOCUMENT, useValue: documentWithShell(shell) },
      ],
    });
    fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('role', 'write');
    fixture.componentRef.setInput('pages', PAGES);
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await settle();
  };
  const go = async (path: string): Promise<void> => {
    await TestBed.inject(Router).navigateByUrl(path);
    await settle();
  };
  const reports = (): unknown[] => shell.navigations.filter((address) => address.startsWith('/__shell/nav#')).map((address) => JSON.parse(decodeURIComponent(address.split('#')[1])));
  const foot = (id: string): HTMLElement => host.querySelector<HTMLElement>(`#kc-frame-nav-${id}`)!;
  const head = (): boolean => host.querySelector('.kc-frame-search, .kc-frame-bell') !== null;

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('without a house is as before, also when the app asks for the house', async () => {
    await setup(fakeShell(), { sharedInHouse: true });
    await go('/settings');

    expect(foot('settings').tagName).toBe('A');
    expect(head()).toBe(true);
    expect(reports()).toEqual([]);
  });

  it('reports its pages as data and opens the one the shell names', async () => {
    await setup(withHouse(), { sharedInHouse: true });

    expect(reports()).toEqual([{ items: [{ id: 'letters', label: 'Letters', icon: 'notes' }] }]);
    shell.post({ kc: 2, type: 'nav-open', id: 'letters' });
    await settle();
    expect(TestBed.inject(Router).url).toBe('/letters');
    shell.post({ kc: 2, type: 'nav-open', id: 'unknown' });
    await settle();
    expect(TestBed.inject(Router).url).toBe('/letters');
  });

  it.each([
    [true, true],
    [false, false],
  ])('tells the outline of the pages that the shared part is in the house: %s', async (sharedInHouse, shared) => {
    await setup(withHouse(), { sharedInHouse });

    expect(TestBed.inject(KcHouseNavService).shared()).toBe(shared);
  });

  it('opens settings and profile in the house once the app says they are shared', async () => {
    await setup(withHouse(), { sharedInHouse: true });

    foot('settings').click();
    foot('profile').click();

    expect(shell.navigations).toContain('/__shell/open?role=home&page=settings&top=0');
    expect(shell.navigations).toContain('/__shell/open?role=home&page=profile&top=0');
  });

  it('keeps what the shell said before the frame of the house was there', async () => {
    shell = withHouse();
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: documentWithShell(shell) }] });
    TestBed.inject(KcShellBridgeService).start();

    shell.post({ kc: 2, type: 'nav', role: 'write', page: 'settings', items: [] });

    expect(TestBed.inject(KcHouseNavService).front()).toEqual({ role: 'write', page: 'settings', items: [], sections: [] });
  });

  it('says so when the house cannot be opened, also from a card before the app shares its settings', async () => {
    await setup(withHouse());
    TestBed.inject(KcShellBridgeService).start();
    await settle();
    const notifier = TestBed.inject(KC_NOTIFIER);

    shell.post({ kc: 2, type: 'open-result', role: 'home', status: 'failed', reason: 'unavailable' });

    expect(notifier.error).toHaveBeenCalledWith('frame.house-failed');
  });

  it('keeps its own settings and profile until then', async () => {
    await setup(withHouse());

    expect(foot('settings').tagName).toBe('A');
    expect(reports()).toEqual([]);
  });

  it('has a plain head on settings and profile', async () => {
    await setup(withHouse(), { footerLinks: [{ id: 'help', label: 'Help', path: '/letters' }] });
    await go('/letters');
    expect(head()).toBe(true);

    await go('/profile');

    expect(head()).toBe(false);
    expect(host.querySelector('.kc-frame-footer a')).toBeNull();
    expect(host.querySelector('.kc-frame-sign-out')).not.toBeNull();
  });

  it('shows the pages of another app as buttons that only give their id', async () => {
    await setup(withHouse(), { pages: [], plain: true, foreignPages: [{ id: 'letters', label: 'Letters', icon: 'no-such-symbol' }] });
    const chosen: string[] = [];
    fixture.componentInstance.foreignPageSelected.subscribe((id) => chosen.push(id));

    const button = host.querySelector<HTMLButtonElement>('button.kc-frame-nav-foreign')!;
    button.click();

    expect(button.getAttribute('aria-label')).toBe('Letters');
    expect(button.querySelector('svg')).not.toBeNull();
    expect(chosen).toEqual(['letters']);
    expect(head()).toBe(false);
  });

  it('gives the house the front app and leads back to it', async () => {
    await setup(withHouse(), { pages: [], plain: true });
    const house = TestBed.inject(KcHouseNavService);

    shell.post({ kc: 2, type: 'nav', role: 'write', page: 'profile', items: [] });
    house.openFrontItem('letters');

    expect(house.front()).toEqual({ role: 'write', page: 'profile', items: [], sections: [] });
    expect(shell.navigations).toContain('/__shell/nav-open?id=letters');
  });

  it('offers a way back in a browser', async () => {
    await setup(fakeShell(null, false), { pages: [], backLink: { href: 'https://app.example.com/', label: 'Back to the app' } });

    const link = host.querySelector<HTMLAnchorElement>('a.kc-frame-nav-back')!;
    expect(link.getAttribute('href')).toBe('https://app.example.com/');
    expect(link.getAttribute('aria-label')).toBe('Back to the app');
  });

  describe('the one settings page', () => {
    const SECTIONS = [
      { id: 'dictation', path: '/settings', fragment: 'dictation', label: 'Dictation' },
      { id: 'style', path: '/settings', fragment: 'style', label: 'Style', symbol: 'notes' },
    ];
    const entry = (id: string): HTMLButtonElement | null => host.querySelector(`#kc-outline-${id}`);

    it('reports the sections of the app as data beside its pages', async () => {
      await setup(withHouse(), { sharedInHouse: true, settingsSections: SECTIONS });

      expect(reports()).toEqual([
        {
          items: [
            { id: 'letters', label: 'Letters', icon: 'notes' },
            { id: 'dictation', label: 'Dictation', icon: 'settings', group: 'settings' },
            { id: 'style', label: 'Style', icon: 'notes', group: 'settings' },
          ],
        },
      ]);
    });

    it('opens the section the shell names, under the same outline', async () => {
      await setup(withHouse(), { sharedInHouse: true, settingsSections: SECTIONS });
      await go('/letters');
      expect(host.querySelector('kc-settings-outline')).toBeNull();

      shell.post({ kc: 2, type: 'nav-open', id: 'style' });
      await settle();

      expect(TestBed.inject(Router).url).toBe('/settings#style');
      expect(entry('app-style')?.getAttribute('aria-current')).toBe('page');
      expect(entry('app-dictation')?.getAttribute('aria-current')).toBeNull();
      entry('common-profile')?.click();
      expect(shell.navigations).toContain('/__shell/open?role=home&page=profile&top=0');
      entry('app-dictation')?.click();
      await settle();
      expect(TestBed.inject(Router).url).toBe('/settings#dictation');
    });

    it('scrolls to the section again on a second click', async () => {
      await setup(withHouse(), { sharedInHouse: true, settingsSections: SECTIONS });
      await go('/settings');
      const block = document.createElement('div');
      block.id = 'style';
      block.scrollIntoView = vi.fn();
      document.body.append(block);

      entry('app-style')?.click();
      await settle();
      expect(block.scrollIntoView).not.toHaveBeenCalled();
      entry('app-style')?.click();
      await settle();

      expect(block.scrollIntoView).toHaveBeenCalledTimes(1);
      block.remove();
    });

    it('gives a section on a page of its own the same plain head and marks the gear', async () => {
      await setup(withHouse(), { sharedInHouse: true, settingsSections: [{ id: 'style', path: '/letters', label: 'Style' }] });
      expect(head()).toBe(true);
      await go('/letters');

      expect(entry('app-style')).not.toBeNull();
      expect(head()).toBe(false);
      expect(foot('settings').getAttribute('aria-current')).toBe('page');
    });

    it('is as before without a house', async () => {
      await setup(fakeShell(), { sharedInHouse: true, settingsSections: SECTIONS });
      await go('/settings');

      expect(host.querySelector('kc-settings-outline')).toBeNull();
    });

    it('names a fifth app it does not know, over its sections', async () => {
      await setup(withHouse(), { plain: true, pages: [] });
      await go('/settings');
      shell.post({ kc: 2, type: 'roles', self: 'home', roles: [{ role: 'dance', name: 'Delta', state: 'answers', handover: false }] });
      shell.post({ kc: 2, type: 'nav', role: 'dance', page: 'settings', items: [{ id: 'steps', label: 'Steps', icon: 'settings', group: 'settings' }] });
      await settle();

      expect(host.querySelector('kc-settings-outline')?.textContent).toContain('Delta');
    });

    it('shows in the house the common points and the sections of the front app, which lead back to it', async () => {
      await setup(withHouse(), { plain: true, pages: [] });
      await go('/settings');
      shell.post({
        kc: 2,
        type: 'nav',
        role: 'write',
        page: 'settings',
        items: [
          { id: 'letters', label: 'Letters', icon: 'notes' },
          { id: 'dictation', label: 'Dictation', icon: 'settings', group: 'settings' },
        ],
      });
      await settle();

      expect(TestBed.inject(KcHouseNavService).front()?.items.map((item) => item.id)).toEqual(['letters']);
      expect(host.querySelectorAll('#kc-outline-app button')).toHaveLength(1);
      expect(entry('common-settings')?.getAttribute('aria-current')).toBe('page');
      entry('app-dictation')?.click();
      expect(shell.navigations).toContain('/__shell/nav-open?id=dictation');
      entry('common-profile')?.click();
      await settle();
      expect(TestBed.inject(Router).url).toBe('/profile');
    });
  });
});
