// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads an app's own build at run time and mounts it: reads its index document past the cache for the hashed file names, adds
 * its stylesheets and runs its main module. An app registers through one global without saying who it is, so the main modules run
 * strictly one after another; the index before and the mount after need no turn, so an app that hangs there holds up no other. Only
 * a main module whose download never ends still does: past a time limit a late app would be taken for the next one. The stylesheets
 * stand in the order the apps were asked for and go when the load fails or is given up. zone.js is the frame's; an app's polyfills
 * are left out.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { KC_FRAME_CONTRACT_VERSION, KC_FRAME_HOST_PROPERTY, KcFrameHost, KcFrameMount } from '../outside/kc-frame-contract';
import { KcFrameStart } from '../outside/kc-frame-start.interface';
import { KC_FRAME_IMPORT } from './kc-frame-import.token';
import { KcFrameAppSource } from './kc-frame-app-source.interface';
import { KcLoadedApp } from './kc-loaded-app.interface';

/** What the frame gives an app it mounts, and what it takes from it. */
type KcFrameOffer = Pick<KcFrameStart, 'nonce' | 'report' | 'othersUnsaved' | 'bar' | 'chat' | 'confirm' | 'toast' | 'ownAddress' | 'quiet' | 'path' | 'followsPage'> &
  Pick<KcFrameHost, 'suggestAboutMe'>;

const POLYFILLS = /(^|\/)polyfills[^/]*\.js$/;

@Injectable({ providedIn: 'root' })
export class KcAppLoaderService {
  private readonly document = inject(DOCUMENT);
  private readonly run = inject(KC_FRAME_IMPORT);
  private readonly mounts = new Map<string, KcFrameMount>();
  private queue: Promise<unknown> = Promise.resolve();
  /** By app name: what the frame of the latest mount takes from it. An app keeps the object it registered through. */
  private readonly takers = new Map<string, NonNullable<KcFrameOffer['suggestAboutMe']>>();

  /**
   * @param signal - Aborted by whoever gives the app up, while it loads or later: its stylesheets go and it is not mounted any more. A
   *   mount that has begun cannot be stopped: should it still end, the app is handed over as usual, for the caller to destroy.
   */
  load(source: KcFrameAppSource, element: HTMLElement, frame: KcFrameOffer, signal?: AbortSignal): Promise<KcLoadedApp> {
    if (frame.suggestAboutMe) this.takers.set(source.name, frame.suggestAboutMe);
    else this.takers.delete(source.name);
    const place = this.document.head.appendChild(this.document.createComment(''));
    signal?.addEventListener('abort', () => place.remove());
    return this.start(source, element, frame, place, signal).finally(() => place.remove());
  }

  private async start(source: KcFrameAppSource, element: HTMLElement, frame: KcFrameOffer, place: Comment, signal?: AbortSignal): Promise<KcLoadedApp> {
    const origin = this.document.baseURI;
    const root = new URL(source.assetBase, origin);
    const answer = await fetch(new URL('index.html', root), { cache: 'no-store', signal });
    if (!answer.ok) throw new Error(`${source.name} did not answer: ${answer.status}`);
    const page = new DOMParser().parseFromString(await answer.text(), 'text/html');
    signal?.throwIfAborted();
    const address = (ref: string): string => new URL(ref, root).href;
    const styles = [...page.querySelectorAll('link[rel=stylesheet]')].map((found) => {
      const link = this.document.createElement('link');
      link.rel = 'stylesheet';
      link.href = address(found.getAttribute('href') ?? '');
      place.before(link);
      return link;
    });
    const scripts = [...page.querySelectorAll('script[type=module][src]')].map((script) => script.getAttribute('src') ?? '').filter((src) => !POLYFILLS.test(src));
    const { suggestAboutMe, ...given } = frame;
    const clear = (): void => styles.forEach((style) => style.remove());
    signal?.addEventListener('abort', clear);
    try {
      const mount = this.mounts.get(source.name) ?? (await this.inTurn(source.name, scripts.map(address), suggestAboutMe !== undefined));
      signal?.throwIfAborted();
      const handle = await mount(element, { ...source, ...given, version: KC_FRAME_CONTRACT_VERSION });
      return { handle, styles };
    } catch (error) {
      clear();
      throw error;
    }
  }

  /** Whether the app is there already is asked in turn too: a module runs only once, so a second load of it at once would not register. */
  private inTurn(name: string, urls: readonly string[], takesSuggestion: boolean): Promise<KcFrameMount> {
    const turn = this.queue.then(async () => {
      const mount = this.mounts.get(name) ?? (await this.register(name, urls, takesSuggestion));
      this.mounts.set(name, mount);
      return mount;
    });
    this.queue = turn.catch(() => undefined);
    return turn;
  }

  private async register(name: string, urls: readonly string[], takesSuggestion: boolean): Promise<KcFrameMount> {
    const view = this.document.defaultView as unknown as Record<string, unknown>;
    let mount: KcFrameMount | null = null;
    const host: KcFrameHost = {
      register: (found) => (mount = found),
      ...(takesSuggestion ? { suggestAboutMe: (suggestion) => this.takers.get(name)?.(suggestion) ?? false } : {}),
    };
    view[KC_FRAME_HOST_PROPERTY] = host;
    try {
      for (const url of urls) await this.run(url);
    } finally {
      delete view[KC_FRAME_HOST_PROPERTY];
    }
    if (mount === null) throw new Error('The app did not register with the frame.');
    return mount;
  }
}
