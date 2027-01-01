// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpRequest } from '@angular/common/http';
import { ApplicationConfig, ApplicationRef, Component, EnvironmentInjector, inject, runInInjectionContext, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, ROUTER_CONFIGURATION, withNavigationErrorHandler } from '@angular/router';
import { NEVER } from 'rxjs';
import { KcBarFieldDirective } from '../../bar/field/kc-bar-field.directive';
import { kcBackgroundContext } from '../../core/background/kc-background-context.helper';
import { kcPageHoldInterceptor } from '../../core/page-update/kc-page-hold.interceptor';
import { KcPageHoldService } from '../../core/page-update/kc-page-hold.service';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { KC_PAGE_LOADER } from '../../reload/kc-page-loader.token';
import { kcReloadOnChunkError } from '../../reload/kc-reload-on-chunk-error.helper';
import { typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcLeaveAnswerService } from '../leave-guard/kc-leave-answer.service';
import { KcFrameHandle, KcFrameMount } from './kc-frame-contract';
import { KC_FRAME_OUTSIDE } from './kc-frame-outside.token';
import { kcStartApp } from './kc-start-app';

const ORIGIN = 'https://frame.example.com';
const failing = () =>
  new Promise<never>((_resolve, reject) => setTimeout(() => reject(new TypeError('Importing a module script failed.'))));

let ownUnsaved = false;
let held = false;
const draft = signal('');
const injectors: Record<'reading' | 'writing', EnvironmentInjector | null> = { reading: null, writing: null };

@Component({ selector: 'kc-reading-stub', template: '<input class="own" />' })
class ReadingComponent {
  constructor() {
    kcReportUnsavedInput({ input: () => ownUnsaved });
    injectors.reading = inject(EnvironmentInjector);
  }
}

/**
 * Its fields are not reported, as those of an app that keeps its text when another page is opened. One holds stored text like a card of
 * the settings, one is the field of an input bar.
 */
@Component({
  selector: 'kc-writing-stub',
  imports: [KcBarFieldDirective],
  template: '<textarea class="other"></textarea><input class="stored" [value]="stored" /><textarea [value]="draft()" [kcBarField]="draft()"></textarea>',
})
class WritingComponent {
  protected readonly stored = 'stored words';
  protected readonly draft = draft;

  constructor() {
    inject(KcPageHoldService).hold(() => held);
    injectors.writing = inject(EnvironmentInjector);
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
  const field = (selector: string) => document.body.querySelector<HTMLInputElement>(selector)!;
  const type = (selector: string): void => {
    field(selector).focus();
    typeInto(field(selector), 'invented words');
  };
  /** A request that gets no answer while the test runs. */
  const request = (app: 'reading' | 'writing', sent: HttpRequest<unknown>): void =>
    void runInInjectionContext(injectors[app]!, () => kcPageHoldInterceptor(sent, () => NEVER)).subscribe();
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
    draft.set('');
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

  it.each(['.other', '.stored'])('asks no more once the text typed into %s is taken back', async (selector) => {
    const before = field(selector).value;
    type(selector);
    typeInto(field(selector), before);

    reading.navigate('/settings');
    await settled();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(notice()).toBeNull();
  });

  it('asks first while something is typed over the stored text of another app', async () => {
    type('.stored');

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('asks first while dictated words stand in the input bar of another app', async () => {
    draft.set('half a sentence');
    injectors.writing!.get(ApplicationRef).tick();

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('leaves a jump to another app to what the apps report', () => {
    const outside = injectors.reading!.get(KC_FRAME_OUTSIDE);
    type('.other');
    expect(outside.othersUnsaved()).toBe(false);

    held = true;
    expect(outside.othersUnsaved()).toBe(true);
  });

  it('asks first while another app records or holds a conversation', async () => {
    held = true;

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it.each(['reading', 'writing'] as const)('happens by itself while %s only reads or asks in the background', async (app) => {
    request(app, new HttpRequest('GET', '/api/entries'));
    request(app, new HttpRequest('POST', '/api/bell', null, { context: kcBackgroundContext() }));

    reading.navigate('/settings');
    await settled();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(notice()).toBeNull();
  });

  it.each(['reading', 'writing'] as const)('asks first while a request of the person in %s has no answer yet', async (app) => {
    request(app, new HttpRequest('POST', '/api/entries', null));

    reading.navigate('/settings');
    await settled();

    expect(assign).not.toHaveBeenCalled();
    expect(notice()).not.toBeNull();
  });

  it('lets the frame finish a sign-out while an app only reads, not while it writes', () => {
    request('writing', new HttpRequest('GET', '/api/entries'));
    expect(writing.unsaved()).toBe(false);

    request('writing', new HttpRequest('PUT', '/api/entries/1', null));
    expect(writing.unsaved()).toBe(true);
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
