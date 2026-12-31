// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KcFrameHost } from '../outside/kc-frame-host.interface';
import { KcAppLoaderService } from './kc-app-loader.service';
import { KC_FRAME_IMPORT } from './kc-frame-import.token';

const source = (name: string) => ({ name, base: `/${name}`, apiBase: `/${name}/api`, assetBase: `/${name}/` });
const INDEX = '<link rel="stylesheet" href="styles.css"><script src="polyfills-A.js" type="module"></script><script src="main-B.js" type="module"></script>';

describe('KcAppLoaderService', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    document.head.querySelectorAll('link[rel=stylesheet]').forEach((link) => link.remove());
  });

  it('loads two apps asked for at once one after another, so each gets its own', async () => {
    const run: string[] = [];
    const mounted: string[] = [];
    vi.stubGlobal('fetch', vi.fn(async () => new Response(INDEX)));
    TestBed.configureTestingModule({
      providers: [
        {
          provide: KC_FRAME_IMPORT,
          useValue: async (url: string) => {
            const host = (window as unknown as { kcFrameHost: KcFrameHost }).kcFrameHost;
            const app = new URL(url).pathname.split('/')[1];
            await new Promise((done) => setTimeout(done, app === 'notes' ? 20 : 0));
            run.push(new URL(url).pathname);
            host.register(async () => (mounted.push(app), { navigate: () => undefined, setVisible: () => undefined, act: () => undefined, unsaved: () => false, destroy: () => undefined }));
          },
        },
      ],
    });
    const loader = TestBed.inject(KcAppLoaderService);
    const frame = { nonce: 'n', report: () => undefined, othersUnsaved: () => false };

    const both = await Promise.all([loader.load(source('notes'), document.body, frame), loader.load(source('talk'), document.body, frame)]);

    expect(run).toEqual(['/notes/main-B.js', '/talk/main-B.js']);
    expect(mounted).toEqual(['notes', 'talk']);
    expect(both.map((app) => app.styles.map((link) => new URL(link.href).pathname))).toEqual([['/notes/styles.css'], ['/talk/styles.css']]);
  });

  it('offers a suggestion only to an app whose frame takes one, and hands it to that app\'s own handler, also after a new mount', async () => {
    const hosts: Record<string, KcFrameHost> = {};
    vi.stubGlobal('fetch', vi.fn(async () => new Response(INDEX)));
    TestBed.configureTestingModule({
      providers: [
        {
          provide: KC_FRAME_IMPORT,
          useValue: async (url: string) => {
            const host = (window as unknown as { kcFrameHost: KcFrameHost }).kcFrameHost;
            hosts[new URL(url).pathname.split('/')[1]] = host;
            host.register(async () => ({ navigate: () => undefined, setVisible: () => undefined, act: () => undefined, unsaved: () => false, destroy: () => undefined }));
          },
        },
      ],
    });
    const loader = TestBed.inject(KcAppLoaderService);
    const frame = { nonce: 'n', report: () => undefined, othersUnsaved: () => false };
    const first: unknown[] = [];
    const second: unknown[] = [];

    await loader.load(source('notes'), document.body, { ...frame, suggestAboutMe: (value) => first.push(value) > 0 });
    await loader.load(source('talk'), document.body, frame);
    await loader.load(source('notes'), document.body, { ...frame, suggestAboutMe: (value) => second.push(value) > 0 });
    const taken = hosts['notes'].suggestAboutMe!({ callName: 'Mira' });

    expect(taken).toBe(true);

    expect(hosts['talk'].suggestAboutMe).toBeUndefined();
    expect(first).toEqual([]);
    expect(second).toEqual([{ callName: 'Mira' }]);
  });

  it('hands an app what the frame says about following the page, and nothing where it says nothing', async () => {
    const given: (boolean | undefined)[] = [];
    vi.stubGlobal('fetch', vi.fn(async () => new Response(INDEX)));
    const run = async (): Promise<void> => {
      (window as unknown as { kcFrameHost: KcFrameHost }).kcFrameHost.register(async (_element, start) => {
        given.push(start.followsPage);
        return { navigate: () => undefined, setVisible: () => undefined, act: () => undefined, unsaved: () => false, destroy: () => undefined };
      });
    };
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_IMPORT, useValue: run }] });
    const loader = TestBed.inject(KcAppLoaderService);
    const frame = { nonce: 'n', report: () => undefined, othersUnsaved: () => false };

    await loader.load(source('notes'), document.body, { ...frame, quiet: true, followsPage: true });
    await loader.load(source('notes'), document.body, { ...frame, quiet: true });

    expect(given).toEqual([true, undefined]);
  });
});
