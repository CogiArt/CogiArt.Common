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

  describe('with an app that hangs, or one name loaded twice at once', () => {
    const FRAME = { nonce: 'n', report: () => undefined, othersUnsaved: () => false };
    const HANDLE = { navigate: () => undefined, setVisible: () => undefined, act: () => undefined, unsaved: () => false, destroy: () => undefined };
    const never = new Promise<never>(() => undefined);
    const appOf = (url: string | URL): string => new URL(url).pathname.split('/')[1];
    const stylesInHead = (): string[] => [...document.head.querySelectorAll<HTMLLinkElement>('link[rel=stylesheet]')].map((link) => new URL(link.href).pathname);

    function loaderOf(start: (host: KcFrameHost, app: string) => void, index: (app: string) => Promise<Response> = async () => new Response(INDEX)): { loader: KcAppLoaderService; run: string[] } {
      const run: string[] = [];
      vi.stubGlobal('fetch', vi.fn((url: URL) => index(appOf(url))));
      // Like the browser: a module that has run is not run again for a second import of its address.
      const once = async (url: string): Promise<void> => {
        if (run.includes(url)) return;
        run.push(url);
        start((window as unknown as { kcFrameHost: KcFrameHost }).kcFrameHost, appOf(url));
      };
      TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_IMPORT, useValue: once }] });
      return { loader: TestBed.inject(KcAppLoaderService), run };
    }

    it('loads the next app while the mount of the one before never ends', async () => {
      const { loader } = loaderOf((host, app) => host.register(() => (app === 'notes' ? never : Promise.resolve(HANDLE))));

      void loader.load(source('notes'), document.body, FRAME);

      expect((await loader.load(source('talk'), document.body, FRAME)).handle).toBe(HANDLE);
    });

    it('loads the next app while the server of the one before never answers', async () => {
      const { loader } = loaderOf(
        (host) => host.register(async () => HANDLE),
        (app) => (app === 'notes' ? never : Promise.resolve(new Response(INDEX))),
      );

      void loader.load(source('notes'), document.body, FRAME);

      expect((await loader.load(source('talk'), document.body, FRAME)).handle).toBe(HANDLE);
    });

    it('runs an app loaded twice at once a single time and mounts it in both places', async () => {
      const places: HTMLElement[] = [];
      const { loader, run } = loaderOf((host) => host.register(async (element) => (places.push(element), HANDLE)));
      const first = document.createElement('div');
      const second = document.createElement('div');

      await Promise.all([loader.load(source('notes'), first, FRAME), loader.load(source('notes'), second, FRAME)]);

      expect(run).toHaveLength(1);
      expect(places).toEqual([first, second]);
    });

    it('offers a suggestion to an app whose first load takes one, also when a second load at once takes none', async () => {
      const hosts: KcFrameHost[] = [];
      const { loader } = loaderOf((host) => (hosts.push(host), host.register(async () => HANDLE)));

      await Promise.all([loader.load(source('notes'), document.body, { ...FRAME, suggestAboutMe: () => true }), loader.load(source('notes'), document.body, FRAME)]);

      expect(hosts.map((host) => typeof host.suggestAboutMe)).toEqual(['function']);
    });

    it('mounts an app that has run before while the main module of another never ends', async () => {
      vi.stubGlobal('fetch', vi.fn(async () => new Response(INDEX)));
      const run = (url: string): Promise<void> | undefined =>
        appOf(url) === 'talk' ? never : void (window as unknown as { kcFrameHost: KcFrameHost }).kcFrameHost.register(async () => HANDLE);
      TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_IMPORT, useValue: run }] });
      const loader = TestBed.inject(KcAppLoaderService);
      await loader.load(source('notes'), document.body, FRAME);

      void loader.load(source('talk'), document.body, FRAME);

      expect((await loader.load(source('notes'), document.body, FRAME)).handle).toBe(HANDLE);
    });

    it('neither adds a stylesheet nor runs anything for an app given up before its server answers', async () => {
      const answers: ((answer: Response) => void)[] = [];
      const { loader, run } = loaderOf(
        (host) => host.register(async () => HANDLE),
        () => new Promise((answer) => answers.push(answer)),
      );
      const end = new AbortController();
      const before = document.head.childNodes.length;
      const load = loader.load(source('notes'), document.body, FRAME, end.signal);

      end.abort();
      expect(document.head.childNodes.length).toBe(before);
      answers[0](new Response(INDEX));

      await expect(load).rejects.toThrow();
      expect(stylesInHead()).toEqual([]);
      expect(run).toEqual([]);
    });

    it('takes only the stylesheets of the load that is given up while it mounts, and still hands over what comes late', async () => {
      const mounts: (() => void)[] = [];
      const { loader } = loaderOf((host) => host.register(() => new Promise((done) => mounts.push(() => done(HANDLE)))));
      const end = new AbortController();
      const first = loader.load(source('notes'), document.body, FRAME, end.signal);
      await vi.waitFor(() => expect(mounts).toHaveLength(1));
      const second = loader.load(source('notes'), document.body, FRAME, new AbortController().signal);
      await vi.waitFor(() => expect(mounts).toHaveLength(2));
      mounts[1]();
      const stands = await second;

      end.abort();

      expect([...document.head.querySelectorAll('link[rel=stylesheet]')]).toEqual(stands.styles);
      mounts[0]();
      expect((await first).handle).toBe(HANDLE);
      expect([...document.head.querySelectorAll('link[rel=stylesheet]')]).toEqual(stands.styles);
    });

    it('keeps the stylesheets in the order the apps were asked for, whichever server answers first', async () => {
      const { loader } = loaderOf(
        (host) => host.register(async () => HANDLE),
        async (app) => {
          await new Promise((done) => setTimeout(done, app === 'notes' ? 20 : 0));
          return new Response(INDEX);
        },
      );

      await Promise.all([loader.load(source('notes'), document.body, FRAME), loader.load(source('talk'), document.body, FRAME)]);

      expect(stylesInHead()).toEqual(['/notes/styles.css', '/talk/styles.css']);
    });

    it.each([
      ['does not register', () => undefined],
      ['cannot be mounted', (host: KcFrameHost) => host.register(() => Promise.reject(new Error('no mount')))],
    ])('leaves no stylesheet behind of an app that %s', async (_what, start) => {
      const { loader } = loaderOf(start);

      await expect(loader.load(source('notes'), document.body, FRAME)).rejects.toThrow();

      expect(stylesInHead()).toEqual([]);
    });
  });
});
