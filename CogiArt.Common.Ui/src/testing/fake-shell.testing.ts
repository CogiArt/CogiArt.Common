// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in window of the client shell for specs: the marker, the webview message channel and a record of the navigations.
 * @param contract - Contract version of the marker; null leaves the marker out
 * @param withWebview - False leaves out window.chrome.webview
 * @param switchesRole - Value of the marker's switchesRole property; omitted leaves it out
 */
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';

export interface FakeShell {
  readonly view: Record<string, unknown>;
  readonly navigations: string[];
  readonly events: string[];
  listeners(): number;
  post(data: unknown): void;
}

export function fakeShell(contract: number | null = 2, withWebview = true, switchesRole?: unknown): FakeShell {
  const listeners = new Set<(event: { data: unknown }) => void>();
  const navigations: string[] = [];
  const events: string[] = [];
  const view: Record<string, unknown> = {
    location: {
      origin: 'http://127.0.0.1:5000',
      assign: (url: string) => {
        navigations.push(url);
        events.push('navigate');
      },
    },
  };
  if (contract !== null) view[KC_SHELL_MARKER] = Object.freeze(switchesRole === undefined ? { contract } : { contract, switchesRole });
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
    listeners: () => listeners.size,
    post: (data) => listeners.forEach((listener) => listener({ data })),
  };
}
