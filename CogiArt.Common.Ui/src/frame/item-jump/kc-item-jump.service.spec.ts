// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KC_NOTIFIER, KcShellBridgeService, KcShellNoticeService } from '../../core';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { KcSectionsConfig } from '../app-sections/kc-sections-config.interface';
import { KcShellAppearanceService } from '../../appearance/kc-shell-appearance.service';
import { KC_SHELL_LISTEN_DELAY_MS } from '../../core/shell/kc-shell-bridge.constants';
import { KcSectionJumpService } from '../app-sections/kc-section-jump.service';
import { KcItemJumpService } from './kc-item-jump.service';

const ITEM = '0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0';
const OTHER = '11111111-2222-3333-4444-555555555555';
const open = (item: string) => ({ kc: 2, type: 'open', page: 'item', section: 'write', item });

describe('KcItemJumpService', () => {
  let shell: FakeShell;
  let notified: string[];
  const signedIn = signal(true);

  const create = async (openItem: unknown = true, config: KcSectionsConfig = {}, at = '/notes', openItemFromPanel?: unknown, appearance?: unknown): Promise<KcItemJumpService> => {
    shell = fakeShell(2, true, undefined, appearance, undefined, undefined, openItem, openItemFromPanel);
    notified = [];
    signedIn.set(true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'letters/:id', canActivate: [() => signedIn() || TestBed.inject(Router).parseUrl('/login')], children: [] },
          { path: 'gone/:id', redirectTo: '/list' },
          { path: '**', children: [] },
        ]),
        { provide: DOCUMENT, useValue: documentWithShell(shell) },
        { provide: KC_NOTIFIER, useValue: { error: (key: string) => notified.push(key) } },
        { provide: KC_SECTIONS_CONFIG, useValue: config },
      ],
    });
    await TestBed.inject(Router).navigateByUrl(at);
    return TestBed.inject(KcItemJumpService);
  };
  const receive = (service: KcItemJumpService, path = 'letters'): void => service.receive((item) => `/${path}/${item}`, { signedIn: () => signedIn() });
  const url = (): string => TestBed.inject(Router).url;
  const settle = (): Promise<unknown> => new Promise((resolve) => setTimeout(resolve));
  const go = async (to: string): Promise<void> => {
    await TestBed.inject(Router).navigateByUrl(to);
    await settle();
  };

  it('asks the shell for an entry of another app', async () => {
    const service = await create();

    expect(service.offered()).toBe(true);
    expect(service.jump('listen', ITEM)).toBe(true);

    expect(shell.navigations).toEqual([`/__shell/open?role=listen&page=item&item=${ITEM}`]);
  });

  it('says so when the shell could not open the entry, and nothing for a failure nobody here asked for', async () => {
    const service = await create();
    shell.post({ kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });
    expect(notified).toEqual([]);

    service.jump('listen', ITEM);
    shell.post({ kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });

    expect(notified).toEqual(['frame.item-jump-failed']);
  });

  it('lets the last jump win between a waiting entry and a section', async () => {
    receive(await create());
    signedIn.set(false);
    shell.post(open(ITEM));
    await settle();
    shell.post({ kc: 2, type: 'open', page: 'settings', section: 'write', top: 0 });
    await settle();

    signedIn.set(true);
    await go('/notes');

    expect(url()).toBe('/notes');
  });

  it('drops a waiting section jump when an entry arrives after it', async () => {
    receive(await create());
    shell.post({ kc: 2, type: 'open', page: 'settings', section: 'write', top: 0 });
    shell.post(open(ITEM));
    await settle();

    expect(TestBed.inject(KcSectionJumpService).pending()).toBeNull();
  });

  it('forgets the asked entry once the shell is asked for a section', async () => {
    const service = await create();
    service.jump('listen', ITEM);
    TestBed.inject(KcShellBridgeService).signal('/__shell/open?role=listen&page=settings');
    shell.post({ kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });

    expect(notified).toEqual([]);
  });

  it.each([[null], [false], ['yes']])('offers no jump when the marker says %s', async (openItem) => {
    const service = await create(openItem);

    expect(service.offered()).toBe(false);
    expect(service.jump('listen', ITEM)).toBe(false);
    expect(shell.navigations).toEqual([]);
  });

  it.each([['ABCDEF00-4b5a-6978-8796-a5b4c3d2e1f0'], ['1'], [`${ITEM}&x=1`], ['']])('sends nothing for the identifier %s', async (item) => {
    const service = await create();

    expect(service.jump('listen', item)).toBe(false);
    expect(shell.navigations).toEqual([]);
  });

  it('goes to the address the app builds from the identifier', async () => {
    receive(await create());

    shell.post(open(ITEM));
    await settle();

    expect(url()).toBe(`/letters/${ITEM}`);
  });

  it('takes the last of two quick jumps', async () => {
    receive(await create());

    shell.post(open(OTHER));
    shell.post(open(ITEM));
    await settle();

    expect(url()).toBe(`/letters/${ITEM}`);
  });

  it('keeps the entry across a sign-in and goes there once', async () => {
    receive(await create());
    signedIn.set(false);
    shell.post(open(ITEM));
    await settle();
    expect(url()).toBe('/login');

    signedIn.set(true);
    await go('/');
    expect(url()).toBe(`/letters/${ITEM}`);

    await go('/notes');
    expect(url()).toBe('/notes');
  });

  it('gives up an entry the app itself turns away while signed in', async () => {
    receive(await create(), 'gone');

    shell.post(open(ITEM));
    await settle();
    expect(url()).toBe('/list');
    await go('/notes');

    expect(url()).toBe('/notes');
  });

  it('stays with unsaved input and says so', async () => {
    receive(await create(true, { hasUnsavedInput: () => true }));

    shell.post(open(ITEM));
    await settle();

    expect(url()).toBe('/notes');
    expect(notified).toEqual(['frame.sections-unsaved']);
  });

  describe('in the chat panel', () => {
    const inPanel = async (openItem: unknown, openItemFromPanel: unknown, appearance?: unknown): Promise<KcItemJumpService> => {
      const service = await create(openItem, {}, '/panel', openItemFromPanel, appearance);
      (shell.view['location'] as { pathname: string }).pathname = '/panel';
      return service;
    };
    const asked = `/__shell/open?role=listen&page=item&item=${ITEM}`;
    const listened = async (): Promise<void> => {
      await vi.waitFor(() => expect(shell.navigations).toContain(asked), { timeout: 3000 });
    };

    it('offers a jump only where the shell says so for the panel', async () => {
      const service = await inPanel(true, undefined);

      expect(service.offered()).toBe(false);
      expect(service.jump('listen', ITEM)).toBe(false);
      expect(shell.navigations).toEqual([]);
    });

    it('tells the shell that it listens before it asks for the entry', async () => {
      const service = await inPanel(true, true);

      expect(service.jump('listen', ITEM)).toBe(true);
      await listened();

      expect(shell.listeners()).toBe(1);
      expect(shell.navigations).toEqual(['/__shell/listen?contract=2', asked]);
    });

    it('keeps a failed jump for the panel to show, without a toast, until the next jump', async () => {
      const service = await inPanel(true, true);
      const notice = TestBed.inject(KcShellNoticeService);
      service.jump('listen', ITEM);
      await listened();

      shell.post({ kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });

      expect(notice.text()).toBe('frame.item-jump-failed');
      expect(notified).toEqual([]);
      service.jump('listen', OTHER);
      expect(notice.text()).toBeNull();
    });
  });

  describe('in the chat panel, around a jump', () => {
    const asked = `/__shell/open?role=listen&page=item&item=${ITEM}`;
    const notFront = { kc: 2, type: 'open-result', role: 'listen', status: 'failed', reason: 'not-front' };
    let clock = 0;

    const jumped = async (appearance?: unknown): Promise<KcItemJumpService> => {
      const service = await create(true, {}, '/panel', true, appearance);
      (shell.view['location'] as { pathname: string }).pathname = '/panel';
      service.jump('listen', ITEM);
      await vi.waitFor(() => expect(shell.navigations).toContain(asked), { timeout: 3000 });
      return service;
    };
    const visibility = (state: DocumentVisibilityState): void => {
      vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(state);
      document.dispatchEvent(new Event('visibilitychange'));
    };
    const sent = (): number => shell.navigations.filter((path) => path === asked).length;
    const settleListen = (): Promise<unknown> => new Promise((resolve) => setTimeout(resolve, KC_SHELL_LISTEN_DELAY_MS * 2));

    beforeEach(() => {
      clock = 0;
      vi.spyOn(performance, 'now').mockImplementation(() => clock);
    });
    afterEach(() => vi.restoreAllMocks());

    it('asks once for two clicks and again after a moment', async () => {
      const service = await create(true, {}, '/panel', true);
      (shell.view['location'] as { pathname: string }).pathname = '/panel';

      expect(service.jump('listen', ITEM)).toBe(true);
      expect(service.jump('listen', ITEM)).toBe(true);
      await vi.waitFor(() => expect(sent()).toBe(1), { timeout: 3000 });
      await settleListen();
      expect(sent()).toBe(1);

      clock = 60_000;
      service.jump('listen', ITEM);
      await vi.waitFor(() => expect(sent()).toBe(2), { timeout: 3000 });
    });

    it('asks again at once after a failed jump', async () => {
      const service = await jumped();
      shell.post({ ...notFront, reason: 'unavailable' });

      service.jump('listen', ITEM);

      await vi.waitFor(() => expect(sent()).toBe(2), { timeout: 3000 });
    });

    it('passes over not-front while the page is hidden, the answer to a second click', async () => {
      await jumped();
      visibility('hidden');

      shell.post(notFront);

      expect(TestBed.inject(KcShellNoticeService).text()).toBeNull();
    });

    it('says not-front while the page is shown, and drops it once the page is hidden', async () => {
      await jumped();
      const notice = TestBed.inject(KcShellNoticeService);

      shell.post(notFront);
      expect(notice.text()).toBe('frame.item-jump-failed');
      visibility('visible');
      expect(notice.text()).toBe('frame.item-jump-failed');
      visibility('hidden');

      expect(notice.text()).toBeNull();
    });

    it('never sends the appearance, also from a panel without the panel frame', async () => {
      await jumped(true);

      TestBed.inject(KcShellAppearanceService).report('dark', 'de');
      await settleListen();

      expect(shell.navigations.filter((path) => path.startsWith('/__shell/appearance'))).toEqual([]);
    });
  });

  it('takes no jump of the panel marker outside the panel', async () => {
    const service = await create(null, {}, '/notes', true);

    expect(service.offered()).toBe(false);
  });

  it('leaves a jump to a section to the section service', async () => {
    receive(await create());

    shell.post({ kc: 2, type: 'open', page: 'settings', section: 'write', top: 0 });
    await settle();

    expect(url()).toBe('/settings');
  });
});
