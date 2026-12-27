// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, inject } from '@angular/core';
import { provideRouter } from '@angular/router';
import { KcFrameChat, KcFrameHandle, KcFrameMount } from './kc-frame-contract';
import { KC_FRAME_OUTSIDE } from './kc-frame-outside.token';
import { kcStartApp } from './kc-start-app';
import { KcStartOptions } from './kc-start-options.interface';

let chat: KcFrameChat | undefined;

@Component({ selector: 'kc-start-stub', template: '' })
class StartStubComponent {
  constructor() {
    chat = inject(KC_FRAME_OUTSIDE).chat;
  }
}

describe('kcStartApp in a chat window that draws the panel', () => {
  const panel = vi.fn();
  const close = vi.fn();
  let handle: KcFrameHandle;

  const start = async (options?: KcStartOptions): Promise<void> => {
    let mount: KcFrameMount | undefined;
    vi.stubGlobal('kcFrameHost', { register: (found: KcFrameMount) => (mount = found) });
    await kcStartApp(StartStubComponent, { providers: [provideRouter([])] }, options);
    const element = document.createElement('div');
    document.body.append(element);
    const frame = { version: 1, name: 'notes', base: '/notes', apiBase: '/notes/api', assetBase: '/notes/', nonce: '', quiet: true, report: () => undefined, othersUnsaved: () => false } as const;
    handle = await mount!(element, { ...frame, chat: { close, open: () => undefined, panel } });
  };

  afterEach(() => {
    handle.destroy();
    vi.unstubAllGlobals();
    chat = undefined;
  });

  it('gives the panel to an app that says it leaves it outside, and tells the frame so', async () => {
    await start({ panelOutside: true });

    expect(chat?.panel).toBe(panel);
    expect(handle.panelOutside).toBe(true);
  });

  it('changes nothing for an app that says nothing', async () => {
    await start();

    expect([chat?.panel, chat?.showAll]).toEqual([undefined, undefined]);
    expect(chat?.close).toBe(close);
    expect('panelOutside' in handle).toBe(false);
  });
});
