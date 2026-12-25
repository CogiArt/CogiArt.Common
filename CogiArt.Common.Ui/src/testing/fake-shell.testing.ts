// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in window of the client shell for specs: the marker, the webview message channel, the window's own events and a record
 * of the navigations, with those a beforeunload handler would have asked about.
 * @param contract - Contract version of the marker; null leaves the marker out
 * @param withWebview - False leaves out window.chrome.webview
 * @param switchesRole - Value of the marker's switchesRole property; omitted leaves it out
 * @param appearance - Value of the marker's appearance property; omitted leaves it out
 * @param signIn - Value of the marker's signIn property; omitted leaves it out
 * @param house - Value of the marker's house property; omitted leaves it out
 * @param openItem - Value of the marker's openItem property; omitted leaves it out
 * @param openItemFromPanel - Value of the marker's openItemFromPanel property; omitted leaves it out
 * @param followsMicrophone - Value of the marker's followsMicrophone property; omitted leaves it out
 * @param documentWithShell - The real document with the fake window as its defaultView, for specs that replace DOCUMENT
 */
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';

export interface FakeShell {
  readonly view: Record<string, unknown>;
  readonly navigations: string[];
  readonly events: string[];
  readonly asked: string[];
  unload(): boolean;
  listeners(): number;
  post(data: unknown): void;
}

export function fakeShell(contract: number | null = 2, withWebview = true, switchesRole?: unknown, appearance?: unknown, signIn?: unknown, house?: unknown, openItem?: unknown, openItemFromPanel?: unknown, followsMicrophone?: unknown): FakeShell {
  const listeners = new Set<(event: { data: unknown }) => void>();
  const navigations: string[] = [];
  const events: string[] = [];
  const asked: string[] = [];
  const page = new EventTarget();
  const unload = (): boolean => !page.dispatchEvent(new Event('beforeunload', { cancelable: true }));
  const view: Record<string, unknown> = {
    addEventListener: page.addEventListener.bind(page),
    removeEventListener: page.removeEventListener.bind(page),
    location: {
      origin: 'http://127.0.0.1:5000',
      assign: (url: string) => {
        if (unload()) asked.push(url);
        navigations.push(url);
        events.push('navigate');
      },
    },
  };
  if (contract !== null) {
    view[KC_SHELL_MARKER] = Object.freeze({ contract, ...(switchesRole === undefined ? {} : { switchesRole }), ...(appearance === undefined ? {} : { appearance }), ...(signIn === undefined ? {} : { signIn }), ...(house === undefined ? {} : { house }), ...(openItem === undefined ? {} : { openItem }), ...(openItemFromPanel === undefined ? {} : { openItemFromPanel }), ...(followsMicrophone === undefined ? {} : { followsMicrophone }) });
  }
  if (withWebview) {
    view['chrome'] = {
      webview: {
        addEventListener: (_type: string, listener: (event: { data: unknown }) => void) => {
          listeners.add(listener);
          events.push('listen');
        },
      },
    };
  }
  return {
    view,
    navigations,
    events,
    asked,
    unload,
    listeners: () => listeners.size,
    post: (data) => listeners.forEach((listener) => listener({ data })),
  };
}

export function documentWithShell(shell: FakeShell): Document {
  const view = Object.assign(shell.view, { innerHeight: 800, navigator: window.navigator, getComputedStyle: window.getComputedStyle.bind(window) });
  return new Proxy(document, {
    get: (target, property) => {
      if (property === 'defaultView') return view;
      const value = Reflect.get(target, property) as unknown;
      return typeof value === 'function' ? value.bind(target) : value;
    },
  });
}
