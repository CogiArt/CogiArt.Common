// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Set-up of the specs of the app's side of the way through the address: a window of its own as the document's window, a channel
 * between tabs that stays in the spec, the HttpClient testing backend and the test translations.
 * @param hash - The fragment of the address
 * @param shell - The window is one of the client shell
 */
import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcHouseChannel } from './kc-house-channel.interface';
import { KC_HOUSE_CHANNEL } from './kc-house-channel.token';
import { KcHouseChannelMessage } from './kc-house-channel-message.type';

export const APP_ORIGIN = 'http://127.0.0.1:5100';
export const HOUSE_PAGE = 'http://127.0.0.1:5000/allow';

export interface HouseReturnContext {
  readonly http: HttpTestingController;
  readonly went: string[];
  readonly posted: KcHouseChannelMessage[];
  closed(): boolean;
  hear(message: unknown): void;
}

export function configureHouseReturn({ hash = '', shell = false, path = '/from-house', search = '' } = {}): HouseReturnContext {
  const went: string[] = [];
  const posted: KcHouseChannelMessage[] = [];
  let listener: ((event: { data: unknown }) => void) | null = null;
  let closed = false;
  const location = {
    origin: APP_ORIGIN,
    pathname: path,
    search,
    hash,
    href: `${APP_ORIGIN}${path}${hash}`,
    assign: (url: string) => void went.push(`assign ${url}`),
    replace: (url: string) => void went.push(`replace ${url}`),
  };
  const history = { state: null, replaceState: () => (location.hash = '') };
  const view = { location, history, close: () => (closed = true), ...(shell ? { [KC_SHELL_MARKER]: { contract: 2 } } : {}) };
  const fakeDocument = new Proxy(document, {
    get: (target, property) => {
      if (property === 'defaultView') return view;
      const value = Reflect.get(target, property) as unknown;
      return typeof value === 'function' ? value.bind(target) : value;
    },
  });
  const channel = (): KcHouseChannel => ({
    postMessage: (message) => void posted.push(message),
    listen: (next) => (listener = next),
    close: () => (listener = null),
  });
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([{ path: '**', children: [] }]),
      kcTestConfig({}),
      kcTestTranslation(),
      { provide: DOCUMENT, useValue: fakeDocument },
      { provide: KC_HOUSE_CHANNEL, useValue: channel },
    ],
  });
  useEnglish();
  return { http: TestBed.inject(HttpTestingController), went, posted, closed: () => closed, hear: (message) => listener?.({ data: message }) };
}
