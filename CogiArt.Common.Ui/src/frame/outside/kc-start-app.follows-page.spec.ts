// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { provideCogiArtCommon, UI_LANGUAGES } from '../../core';
import { LanguageService } from '../../language/language.service';
import { ThemeService } from '../../theme/theme.service';
import { KcFrameHandle, KcFrameMount } from './kc-frame-contract';
import { KcFrameStart } from './kc-frame-start.interface';
import { kcStartApp } from './kc-start-app';

@Component({ selector: 'kc-follow-stub', template: '' })
class FollowStubComponent {}

describe('theme and language of a page an app is mounted in', () => {
  const root = document.documentElement;
  let handle: KcFrameHandle;

  /** The app has a stored choice of its own that differs from the page. */
  const start = async (how: Pick<KcFrameStart, 'quiet' | 'path' | 'followsPage'>): Promise<(string | null)[]> => {
    localStorage.setItem('notes.theme', 'dark');
    localStorage.setItem('notes.language', 'it');
    root.setAttribute('data-theme', 'light');
    root.lang = 'de';
    let mount: KcFrameMount | undefined;
    vi.stubGlobal('kcFrameHost', { register: (found: KcFrameMount) => (mount = found) });
    await kcStartApp(FollowStubComponent, {
      providers: [
        provideRouter([]),
        provideCogiArtCommon({ storagePrefix: 'notes.', appName: 'Notes', supportedLanguages: UI_LANGUAGES, fallbackLanguage: 'en', notifier: { error: () => undefined } }),
        importProvidersFrom(TranslateModule.forRoot()),
        provideAppInitializer(() => {
          inject(ThemeService).start();
          return inject(LanguageService).start();
        }),
      ],
    });
    const element = document.createElement('div');
    document.body.append(element);
    const frame = { version: 1, name: 'notes', base: '/notes', apiBase: '/notes/api', assetBase: '/notes/', nonce: '', report: () => undefined, othersUnsaved: () => false } as const;
    handle = await mount!(element, { ...frame, ...how });
    return [root.getAttribute('data-theme'), root.lang];
  };

  afterEach(() => {
    handle.destroy();
    vi.unstubAllGlobals();
    localStorage.clear();
    root.removeAttribute('data-theme');
    root.lang = '';
    window.history.replaceState(null, '', '/');
  });

  it('stay as they are for a quiet app that follows the page', async () => {
    expect(await start({ quiet: true, path: '/cards', followsPage: true })).toEqual(['light', 'de']);
  });

  it('are those of a quiet app that says nothing', async () => {
    expect(await start({ quiet: true, path: '/cards' })).toEqual(['dark', 'it']);
  });

  it('stay as they are for every other app that says nothing', async () => {
    expect(await start({})).toEqual(['light', 'de']);
  });
});
