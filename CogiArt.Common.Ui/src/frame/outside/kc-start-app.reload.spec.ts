// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ApplicationConfig, Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, ROUTER_CONFIGURATION, withNavigationErrorHandler } from '@angular/router';
import { KcPageHoldService } from '../../core/page-update/kc-page-hold.service';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { KC_PAGE_LOADER } from '../../reload/kc-page-loader.token';
import { kcReloadOnChunkError } from '../../reload/kc-reload-on-chunk-error.helper';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcLeaveAnswerService } from '../leave-guard/kc-leave-answer.service';
import { KcFrameHandle, KcFrameMount } from './kc-frame-contract';
import { kcStartApp } from './kc-start-app';

const ORIGIN = 'https://frame.example.com';
const failing = () =>
  new Promise<never>((_resolve, reject) => setTimeout(() => reject(new TypeError('Importing a module script failed.'))));

let ownUnsaved = false;
let held = false;

@Component({ selector: 'kc-reading-stub', template: '<input class="own" />' })
class ReadingComponent {
  constructor() {
    kcReportUnsavedInput({ input: () => ownUnsaved });
  }
}

/** Its field is not reported, as that of an app that keeps its text when another page is opened. */
@Component({ selector: 'kc-writing-stub', template: '<textarea class="other"></textarea>' })
class WritingComponent {
  constructor() {
    inject(KcPageHoldService).hold(() => held);
  }
}

@Component({ template: '' })
class PageComponent {}

describe('the reload after an update inside a frame', () => {
  const assign = vi.fn<(url: string) => void>();
  let reading: KcFrameHandle;
  let writing: KcFrameHandle;
  let hosts: HTMLElement[];
  let taken: boolean;

  const notice = () => document.body.querySelector<HTMLElement>('kc-reload-notice');
  const type = (selector: string): void => {
    document.body.querySelector<HTMLInputElement>(selector)!.value = 'invented words';
  };
  const settled = () => vi.waitFor(() => expect(assign.mock.calls.length > 0 || notice() !== null).toBe(true));

  async function mount(root: typeof ReadingComponent | typeof WritingComponent, name: string, othersUnsaved: () => boolean): Promise<KcFrameHandle> {
    let found: KcFrameMount | undefined;
    vi.stubGlobal('kcFrameHost', { register: (given: KcFrameMount) => (found = given) });
    const config: ApplicationConfig = {
      providers: [
        provideRouter(
          [
            { path: '', component: PageComponent, canDeactivate: [() => (inject(KcLeaveAnswerService).remember(), true)] },
            { path: 'settings', loadComponent: failing },
            { path: 'login', loadComponent: failing },
          ],
          withNavigationErrorHandler(kcReloadOnChunkError),
        ),
        // The frame does not wait for a navigation; here its failure must not end as an unhandled rejection.
        { provide: ROUTER_CONFIGURATION, useValue: { resolveNavigationPromiseOnError: true } },
        kcTestConfig(),
        kcTestTranslation(),
        { provide: KC_PAGE_LOADER, useValue: { origin: ORIGIN, baseUri: `${ORIGIN}/`, assign, reachable: () => Promise.resolve(true) } },
      ],
    };
    await kcStartApp(root, config);
    const element = document.createElement('div');
    document.body.append(element);
    hosts.push(element);
    return found!(element, { version: 1, name, base: `/${name}`, apiBase: `/${name}/api`, assetBase: `/${name}/`, nonce: '', quiet: true, report: () => undefined, othersUnsaved });
  }

  beforeEach(async () => {
    ownUnsaved = false;
    held = false;
    hosts = [];
    taken = false;
    assign.mockReset();
    sessionStorage.clear();
    reading = await mount(ReadingComponent, 'reading', () => writing.unsaved());
    writing = await mount(WritingComponent, 'writing', () => reading.unsaved());
  });

  afterEach(() => {
    if (!taken) reading.destroy();
    writing.destroy();
    hosts.forEach((host) => host.remove());
    document.body.querySelectorAll('kc-reload-notice, .closing-dialog').forEach((element) => element.remove());
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('happens by itself while nothing would be lost, its own field and a dialog that is closing included', async () => {
    type('.own');
    const dialog = document.createElement('div');
    dialog.className = 'closing-dialog modal show';
    dialog.setAttribute('role', 'dialog');
    document.body.append(dialog);

    reading.navigate('/settings');
    await settled();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(notice()).toBeNull();
  });

  it('asks first while text another app does not report stands in its field', async () => {
    type('.other');

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('asks first while another app records or holds a conversation', async () => {
    held = true;

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('takes a discard for its own page, but not for the text of another app', async () => {
    reading.navigate('/');
    await new Promise((resolve) => setTimeout(resolve, 20));
    ownUnsaved = true;
    reading.navigate('/settings');
    await settled();
    expect(notice()).toBeNull();
    assign.mockReset();

    type('.other');
    reading.navigate('/login');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('leaves no question behind once the frame has taken the app away after a sign-out', async () => {
    type('.other');
    reading.navigate('/login');
    await settled();
    expect(notice()).not.toBeNull();

    reading.destroy();
    taken = true;

    expect(notice()).toBeNull();
  });
});
