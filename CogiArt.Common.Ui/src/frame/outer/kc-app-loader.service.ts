// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads an app's own build at run time and mounts it: reads its index document past the cache for the hashed file names, adds
 * its stylesheets and runs its main module. An app registers through one global without saying who it is, so apps are loaded
 * strictly one after another. zone.js is the frame's; an app's polyfills are left out.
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

  load(source: KcFrameAppSource, element: HTMLElement, frame: KcFrameOffer): Promise<KcLoadedApp> {
    const loaded = this.queue.then(() => this.start(source, element, frame));
    this.queue = loaded.catch(() => undefined);
    return loaded;
  }

  private async start(source: KcFrameAppSource, element: HTMLElement, frame: KcFrameOffer): Promise<KcLoadedApp> {
    const origin = this.document.baseURI;
    const root = new URL(source.assetBase, origin);
    const answer = await fetch(new URL('index.html', root), { cache: 'no-store' });
    if (!answer.ok) throw new Error(`${source.name} did not answer: ${answer.status}`);
    const page = new DOMParser().parseFromString(await answer.text(), 'text/html');
    const address = (ref: string): string => new URL(ref, root).href;
    const styles = [...page.querySelectorAll('link[rel=stylesheet]')].map((found) => {
      const link = this.document.createElement('link');
      link.rel = 'stylesheet';
      link.href = address(found.getAttribute('href') ?? '');
      this.document.head.append(link);
      return link;
    });
    const scripts = [...page.querySelectorAll('script[type=module][src]')].map((script) => script.getAttribute('src') ?? '').filter((src) => !POLYFILLS.test(src));
    const { suggestAboutMe, ...given } = frame;
    if (suggestAboutMe) this.takers.set(source.name, suggestAboutMe);
    else this.takers.delete(source.name);
    const mount = this.mounts.get(source.name) ?? (await this.register(source.name, scripts.map(address)));
    this.mounts.set(source.name, mount);
    const handle = await mount(element, { ...source, ...given, version: KC_FRAME_CONTRACT_VERSION });
    return { handle, styles };
  }

  private async register(name: string, urls: readonly string[]): Promise<KcFrameMount> {
    const view = this.document.defaultView as unknown as Record<string, unknown>;
    let mount: KcFrameMount | null = null;
    const host: KcFrameHost = {
      register: (found) => (mount = found),
      ...(this.takers.has(name) ? { suggestAboutMe: (suggestion) => this.takers.get(name)?.(suggestion) ?? false } : {}),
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
