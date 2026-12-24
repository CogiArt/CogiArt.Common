// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KC_NOTIFIER } from '../../core';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { KcSectionJumpService } from './kc-section-jump.service';
import { KC_SECTIONS_CONFIG } from './kc-sections-config.token';
import { KcSectionsConfig } from './kc-sections-config.interface';
import { KcUnsavedInputService } from '../../core';

const open = (page: string, top = 240) => ({ kc: 2, type: 'open', page, section: 'write', top });

describe('KcSectionJumpService', () => {
  let shell: FakeShell;
  let notified: string[];

  const create = async (config: KcSectionsConfig = {}, at = '/notes'): Promise<KcSectionJumpService> => {
    shell = fakeShell();
    notified = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: DOCUMENT, useValue: documentWithShell(shell) },
        { provide: KC_NOTIFIER, useValue: { error: (key: string) => notified.push(key) } },
        { provide: KC_SECTIONS_CONFIG, useValue: config },
      ],
    });
    await TestBed.inject(Router).navigateByUrl(at);
    const service = TestBed.inject(KcSectionJumpService);
    service.start();
    return service;
  };
  const url = (): string => TestBed.inject(Router).url;
  const settle = (): Promise<unknown> => new Promise((resolve) => setTimeout(resolve));

  it('says that the page listens', async () => {
    await create();
    await new Promise((resolve) => setTimeout(resolve, 300));

    expect(shell.navigations).toEqual(['/__shell/listen?contract=2']);
  });

  it('keeps the latest jump until the page takes it and goes to that page', async () => {
    const service = await create();

    shell.post(open('profile', 100));
    shell.post(open('settings', 240));
    await settle();

    expect(service.pending()).toEqual({ page: 'settings', section: 'write', top: 240 });
    expect(url()).toBe('/settings');
    service.take(service.pending()!);
    expect(service.pending()).toBeNull();
  });

  it('keeps a newer jump when an older one is taken', async () => {
    const service = await create();
    shell.post(open('settings', 100));
    const older = service.pending()!;

    shell.post(open('settings', 200));
    service.take(older);

    expect(service.pending()?.top).toBe(200);
  });

  it('limits the height to the window', async () => {
    const service = await create();

    shell.post(open('settings', 5000));
    expect(service.pending()?.top).toBe(800);
    shell.post(open('settings', -5));
    expect(service.pending()?.top).toBe(0);
  });

  it('goes to the route the app named', async () => {
    await create({ paths: { settings: '/options' } });

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/options');
  });

  it('stays with unsaved input and says so', async () => {
    const service = await create({ hasUnsavedInput: () => true });

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/notes');
    expect(notified).toEqual(['frame.sections-unsaved']);
    expect(service.pending()).toBeNull();
  });

  it('moves on the page already shown, also with unsaved input', async () => {
    const service = await create({ hasUnsavedInput: () => true }, '/settings?x=1');

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/settings?x=1');
    expect(notified).toEqual([]);
    expect(service.pending()?.top).toBe(240);
  });


  it('stays while a card reports unsaved input, although the app says none', async () => {
    const service = await create({ hasUnsavedInput: () => false });
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/notes');
    expect(notified).toEqual(['frame.sections-unsaved']);
    expect(service.pending()).toBeNull();
  });

  describe('open for the own role (the settings command of the shell)', () => {
    const own = { kc: 2, type: 'open', page: 'settings', section: 'write', top: 0 };
    const roles = { kc: 2, type: 'roles', self: 'write', roles: [] };

    it('goes to the own section from another page and keeps the jump for that page', async () => {
      const service = await create();

      shell.post(roles);
      shell.post(own);
      await settle();

      expect(url()).toBe('/settings');
      expect(service.pending()).toEqual({ page: 'settings', section: 'write', top: 0 });
      expect(notified).toEqual([]);
    });

    it.each([
      ['unsaved input', { input: () => true }, 'frame.sections-unsaved'],
      ['a value shown once', { once: () => true }, 'frame.sections-unsaved-once'],
    ])('stays with %s and says so', async (_label, report, message) => {
      const service = await create();
      TestBed.inject(KcUnsavedInputService).register(report);

      shell.post(roles);
      shell.post(own);
      await settle();

      expect(url()).toBe('/notes');
      expect(notified).toEqual([message]);
      expect(service.pending()).toBeNull();
    });
  });

  it.each([false, true])('passes over a jump to a section in the chat panel (unsaved input: %s), so the conversation stays', async (unsaved) => {
    const service = await create({ hasUnsavedInput: () => unsaved }, '/panel');
    (shell.view['location'] as { pathname?: string }).pathname = '/panel';

    shell.post(open('settings'));
    shell.post(open('profile'));
    await settle();

    expect(url()).toBe('/panel');
    expect(service.pending()).toBeNull();
    expect(service.refused()).toBeNull();
    expect(notified).toEqual([]);
  });

  it('stays while a value shown once is on the page and names it', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ once: () => true });

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/notes');
    expect(notified).toEqual(['frame.sections-unsaved-once']);
  });

  it('stays while a predicate watched by the unsaved input service is true', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).watch(() => true);

    shell.post(open('settings'));
    await settle();

    expect(url()).toBe('/notes');
    expect(notified).toEqual(['frame.sections-unsaved']);
  });
});
