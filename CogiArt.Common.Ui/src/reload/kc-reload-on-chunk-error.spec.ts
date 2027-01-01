// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withNavigationErrorHandler } from '@angular/router';
import { KcPageHoldService, KcUnsavedInputService } from '../core';
import { KC_SECTIONS_CONFIG } from '../frame/app-sections/kc-sections-config.token';
import { KcLeaveAnswerService } from '../frame/leave-guard/kc-leave-answer.service';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KC_PAGE_LOADER } from './kc-page-loader.token';
import { KC_RELOAD_MARKS_KEY } from './kc-reload.constants';
import { kcReloadOnCatalogueError } from './kc-reload-on-catalogue-error.helper';
import { kcReloadOnChunkError } from './kc-reload-on-chunk-error.helper';

const ORIGIN = 'https://app.example.com';
const CHROMIUM = `Failed to fetch dynamically imported module: ${ORIGIN}/chunk-OLD.js`;
const FIREFOX = `error loading dynamically imported module: ${ORIGIN}/chunk-OLD.js`;
const SAFARI = 'Importing a module script failed.';

@Component({ template: '' })
class PageComponent {}

describe('kcReloadOnChunkError', () => {
  let failure = CHROMIUM;
  let reachable = true;
  let assign: ReturnType<typeof vi.fn<(url: string) => void>>;
  let appUnsaved = false;

  const start = () => {
    TestBed.resetTestingModule();
    const failing = () => Promise.reject(new TypeError(failure));
    TestBed.configureTestingModule({
      providers: [
        provideRouter(
          [
            { path: '', component: PageComponent },
            { path: 'settings', loadComponent: failing },
            { path: 'other', loadComponent: failing },
          ],
          withNavigationErrorHandler(kcReloadOnChunkError),
        ),
        kcTestTranslation(),
        { provide: KC_SECTIONS_CONFIG, useValue: { hasUnsavedInput: () => appUnsaved } },
        {
          provide: KC_PAGE_LOADER,
          useValue: { origin: ORIGIN, baseUri: `${ORIGIN}/`, assign, reachable: () => Promise.resolve(reachable) },
        },
      ],
    });
    useEnglish();
    return TestBed.inject(Router);
  };

  const settle = () => new Promise((resolve) => setTimeout(resolve));
  const fail = async (router: Router, url: string) => {
    await router.navigateByUrl(url).catch((error: unknown) => error);
    await settle();
    TestBed.tick();
  };
  const notice = () => document.body.querySelector<HTMLElement>('kc-reload-notice');
  const button = (name: string) => notice()!.querySelector<HTMLButtonElement>(`button[data-kc-action="${name}"]`)!;

  beforeEach(() => {
    failure = CHROMIUM;
    reachable = true;
    appUnsaved = false;
    assign = vi.fn<(url: string) => void>();
    sessionStorage.clear();
  });

  afterEach(() => document.body.querySelectorAll('kc-reload-notice').forEach((element) => element.remove()));

  it.each([CHROMIUM, FIREFOX, SAFARI])('loads the target once in full when a part cannot be loaded: %s', async (message) => {
    failure = message;

    await fail(start(), '/settings?tab=1#x');

    expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/settings?tab=1#x`);
    expect(notice()).toBeNull();
  });

  it('leaves every other navigation error as it was', async () => {
    failure = 'something else';
    const router = start();

    await expect(router.navigateByUrl('/settings')).rejects.toThrow('something else');
    await settle();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).toBeNull();
  });

  it('shows a message instead of loading again when the reload did not help', async () => {
    await fail(start(), '/settings');

    await fail(start(), '/settings');

    expect(assign).toHaveBeenCalledTimes(1);
    expect(notice()?.textContent).toContain('could not be loaded');
    expect(notice()?.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('does not go round between two pages either', async () => {
    await fail(start(), '/settings');
    await fail(start(), '/other');

    await fail(start(), '/settings');

    expect(assign).toHaveBeenCalledTimes(2);
    expect(notice()).not.toBeNull();
  });

  it('offers only Reload while no page is on screen yet', async () => {
    reachable = false;

    await fail(start(), '/settings');

    expect(notice()!.querySelector('[data-kc-action="stay"]')).toBeNull();
    expect(button('reload')).not.toBeNull();
  });

  it('offers to stay once a page is on screen', async () => {
    reachable = false;
    const router = start();
    await router.navigateByUrl('/');

    await fail(router, '/settings');

    expect(button('stay')).not.toBeNull();
  });

  it('asks first while a recording or a conversation runs, without a frame too', async () => {
    const router = start();
    const release = TestBed.inject(KcPageHoldService).hold(() => true);

    await fail(router, '/settings');

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
    release();
  });

  it('does not ask again when the owner already agreed to discard for this navigation', async () => {
    const router = start();
    router.resetConfig([
      { path: '', component: PageComponent, canDeactivate: [() => (inject(KcLeaveAnswerService).remember(), true)] },
      { path: 'settings', loadComponent: () => Promise.reject(new TypeError(CHROMIUM)) },
    ]);
    await router.navigateByUrl('/');
    appUnsaved = true;

    await fail(router, '/settings');

    expect(assign).toHaveBeenCalledTimes(1);
    expect(notice()).toBeNull();
  });

  it('loads the page again and hands back the texts of the message when the library texts cannot be loaded', async () => {
    start();
    const failed = TestBed.runInInjectionContext(() => kcReloadOnCatalogueError());

    expect(failed(new Error('no network'), 'de')).toBeNull();
    const texts = failed(new TypeError(CHROMIUM), 'de');
    await settle();
    await settle();

    expect(texts?.['reload.reload']).toBe('Neu laden');
    expect(assign).toHaveBeenCalledTimes(1);
  });

  it('loads again after a later update', async () => {
    sessionStorage.setItem(KC_RELOAD_MARKS_KEY, JSON.stringify({ [`${ORIGIN}/settings`]: Date.now() - 3_600_000 }));

    await fail(start(), '/settings');

    expect(assign).toHaveBeenCalledTimes(1);
  });

  it('keeps the page and says so while the server does not answer', async () => {
    reachable = false;

    await fail(start(), '/settings');

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('asks before it loads while a card holds unsaved input, and loads on the answer', async () => {
    const router = start();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });

    await fail(router, '/settings');

    expect(assign).not.toHaveBeenCalled();
    expect(notice()?.textContent).toContain('lost');
    button('reload').click();
    await settle();
    expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/settings`);
  });

  it('asks for unsaved input of the app as well, and stays on the answer', async () => {
    appUnsaved = true;
    const router = start();
    await router.navigateByUrl('/');

    await fail(router, '/settings');

    button('stay').click();
    TestBed.tick();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).toBeNull();
  });

  it('loads when the owner asks for it, although the address did not answer', async () => {
    reachable = false;
    await fail(start(), '/settings');

    button('reload').click();
    await settle();

    expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/settings`);
  });

  it('shows one message however often it fails', async () => {
    reachable = false;
    const router = start();

    await fail(router, '/settings');
    await fail(router, '/other');

    expect(document.body.querySelectorAll('kc-reload-notice')).toHaveLength(1);
  });

  it('loads nothing outside its own origin', async () => {
    const router = start();
    (TestBed.inject(KC_PAGE_LOADER) as { baseUri: string }).baseUri = 'https://elsewhere.example.com/';

    await fail(router, '/settings');

    expect(assign).not.toHaveBeenCalled();
  });
});
