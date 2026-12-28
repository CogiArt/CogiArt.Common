// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcFrameHandle, KcFrameHost, KcFrameMount } from './kc-frame-contract';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from './kc-frame-outside.token';
import { kcStartApp } from './kc-start-app';

let outside: KcFrameOutside;

@Component({ selector: 'kc-about-me-stub', template: '' })
class StubComponent {
  constructor() {
    outside = inject(KC_FRAME_OUTSIDE);
  }
}

describe('kcStartApp: the suggestion for «About me»', () => {
  let handle: KcFrameHandle;

  async function start(host: Partial<KcFrameHost>): Promise<void> {
    let mount: KcFrameMount | undefined;
    vi.stubGlobal('kcFrameHost', { ...host, register: (found: KcFrameMount) => (mount = found) });
    await kcStartApp(StubComponent, { providers: [provideRouter([]), kcTestConfig(), kcTestTranslation()] });
    const element = document.createElement('div');
    document.body.append(element);
    handle = await mount!(element, { version: 1, name: 'notes', base: '/notes', apiBase: '/notes/api', assetBase: '/notes/', nonce: '', quiet: true, report: () => undefined, othersUnsaved: () => false });
  }

  afterEach(() => {
    handle.destroy();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('hands it to the frame that takes one', async () => {
    const suggestAboutMe = vi.fn(() => false);
    await start({ suggestAboutMe });

    expect(outside.suggestAboutMe!({ callName: 'Mira' })).toBe(false);

    expect(suggestAboutMe).toHaveBeenCalledExactlyOnceWith({ callName: 'Mira' });
  });

  it('offers nothing where the frame takes none', async () => {
    await start({});

    expect(outside.suggestAboutMe).toBeUndefined();
  });
});
