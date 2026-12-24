// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KC_NOTIFIER, KcShellBridgeService, KcShellNoticeService } from '../../core';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { KC_SECTIONS_CONFIG } from '../app-sections/kc-sections-config.token';
import { KcSectionsConfig } from '../app-sections/kc-sections-config.interface';
import { KcSectionJumpService } from '../app-sections/kc-section-jump.service';
import { KcItemJumpService } from './kc-item-jump.service';

const ITEM = '0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0';
const OTHER = '11111111-2222-3333-4444-555555555555';
const open = (item: string) => ({ kc: 2, type: 'open', page: 'item', section: 'write', item });

describe('KcItemJumpService', () => {
  let shell: FakeShell;
  let notified: string[];
  const signedIn = signal(true);

  const create = async (openItem: unknown = true, config: KcSectionsConfig = {}, at = '/notes', openItemFromPanel?: unknown): Promise<KcItemJumpService> => {
    shell = fakeShell(2, true, undefined, undefined, undefined, undefined, openItem, openItemFromPanel);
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
    const inPanel = async (openItem: unknown, openItemFromPanel: unknown): Promise<KcItemJumpService> => {
      const service = await create(openItem, {}, '/panel', openItemFromPanel);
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
