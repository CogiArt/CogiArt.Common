// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { APP_BASE_HREF, LocationChangeListener, LocationStrategy, PathLocationStrategy } from '@angular/common';
import { HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { APP_ID, ApplicationConfig, ApplicationRef, CSP_NONCE, Injectable, reflectComponentType, Type } from '@angular/core';
import { Router } from '@angular/router';
import { bootstrapApplication, createApplication, EventManager, Title } from '@angular/platform-browser';
import { NgbModal, NgbOffcanvas } from '@ng-bootstrap/ng-bootstrap';
import { KC_NOTIFIER, KC_OPENED_API_BASE } from '../../core/kc-tokens';
import { KC_FOLLOWS_PAGE } from '../../core/page-appearance/kc-follows-page.token';
import { KcToastNotifier } from '../toast/kc-toast-notifier.service';
import { KcPageHoldService } from '../../core/page-update/kc-page-hold.service';
import { kcPageShowsInputOutside } from '../../core/page-update/kc-page-shows-work.helper';
import { KcUnsavedInputService } from '../../core/unsaved-input/kc-unsaved-input.service';
import { KC_FRAME_CONTRACT_VERSION, KC_FRAME_HOST_PROPERTY, KcFrameAction, KcFrameHandle, KcFrameHost, KcFrameStart } from './kc-frame-contract';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from './kc-frame-outside.token';
import { KcFrontEventManager } from './kc-front-event-manager';
import { KcFrontTitle } from './kc-front-title';
import { KcQuietLocationStrategy } from './kc-quiet-location-strategy';
import { KcFrontService } from './kc-front.service';
import { KcStartOptions } from './kc-start-options.interface';

const API_URL = /^\/api(?=\/|\?|$)/;
const ASSET_URL = /^(?:\.\/|\/)?assets\//;

/**
 * The start of an app in its main file. Without a frame around it this is bootstrapApplication. Inside a frame the app hands the
 * frame a way to mount it: as its own Angular application in an element of the frame, under its own prefix, with the frame
 * drawing everything around its content.
 * @param options - What the app leaves to a frame that can do it; without a frame it changes nothing
 */
export function kcStartApp(root: Type<unknown>, config: ApplicationConfig, options: KcStartOptions = {}): Promise<unknown> {
  const host = (globalThis as { [KC_FRAME_HOST_PROPERTY]?: KcFrameHost })[KC_FRAME_HOST_PROPERTY];
  if (host === undefined) return bootstrapApplication(root, config);
  host.register((element, start) => mount(root, config, options, element, start, host));
  return Promise.resolve();
}

/** An address of the app's own server or files, as the frame serves it. */
export function kcFrameUrl(url: string, start: Pick<KcFrameStart, 'apiBase' | 'assetBase'>): string {
  if (API_URL.test(url)) return url.replace(API_URL, start.apiBase);
  return ASSET_URL.test(url) ? start.assetBase + url.replace(/^\.?\//, '') : url;
}

async function mount(root: Type<unknown>, config: ApplicationConfig, options: KcStartOptions, element: HTMLElement, start: KcFrameStart, host: KcFrameHost): Promise<KcFrameHandle> {
  if (start.version !== KC_FRAME_CONTRACT_VERSION) throw new Error(`Frame contract ${start.version} is not supported.`);
  const actions = new Set<(action: KcFrameAction) => void>();
  const outside: KcFrameOutside = {
    report: (shell) => start.report({ version: KC_FRAME_CONTRACT_VERSION, shell }),
    onAction: (handler) => {
      actions.add(handler);
      return () => actions.delete(handler);
    },
    // An app may keep its text to itself as long as only its own page is left: a reload of the document takes that too.
    othersUnsaved: () => start.othersUnsaved() || kcPageShowsInputOutside(document, element),
    ownAddress: start.ownAddress,
    ...(start.bar ? { bar: start.bar } : {}),
    ...(start.chat ? { chat: options.panelOutside ? start.chat : { ...start.chat, panel: undefined } } : {}),
    toast: (toast) => start.toast?.(toast),
    confirm: (request) => start.confirm?.(request) ?? Promise.resolve(),
    ...(host.suggestAboutMe ? { suggestAboutMe: (suggestion) => host.suggestAboutMe?.(suggestion) ?? false } : {}),
  };
  const prefixed: HttpInterceptorFn = (request, next) => {
    const url = kcFrameUrl(request.url, start);
    return next(url === request.url ? request : request.clone({ url }));
  };
  /** Back and forward reach the router only for addresses of this app. */
  @Injectable()
  class OwnPrefix extends PathLocationStrategy {
    override onPopState(listener: LocationChangeListener): void {
      super.onPopState((event) => {
        const path = window.location.pathname;
        if (path === start.base || path.startsWith(`${start.base}/`)) listener(event);
      });
    }
  }
  const app: ApplicationRef = await createApplication({
    providers: [
      ...config.providers,
      { provide: APP_ID, useValue: start.name },
      { provide: CSP_NONCE, useValue: start.nonce },
      { provide: APP_BASE_HREF, useValue: start.base },
      start.quiet
        ? { provide: LocationStrategy, useFactory: () => new KcQuietLocationStrategy().startAt(start.path ?? '') }
        : { provide: LocationStrategy, useClass: OwnPrefix },
      { provide: KC_FRAME_OUTSIDE, useValue: outside },
      { provide: KC_OPENED_API_BASE, useValue: start.apiBase },
      { provide: KC_FOLLOWS_PAGE, useValue: start.followsPage ?? start.quiet !== true },
      // The library's own words go to the frame's toasts, which stay clear of the input bar.
      ...(start.toast ? [KcToastNotifier, { provide: KC_NOTIFIER, useExisting: KcToastNotifier }] : []),
      { provide: EventManager, useClass: KcFrontEventManager },
      { provide: Title, useClass: KcFrontTitle },
      provideHttpClient(withInterceptors([prefixed])),
    ],
  });
  const selector = reflectComponentType(root)?.selector ?? 'app-root';
  const node = document.createElement(selector);
  element.append(node);
  app.bootstrap(root, node);
  const injector = app.injector;
  const front = injector.get(KcFrontService);
  return {
    ...(options.panelOutside ? { panelOutside: true } : {}),
    navigate: (path) => void injector.get(Router).navigateByUrl(path),
    setVisible: (visible) => {
      front.set(visible);
      if (visible) return;
      injector.get(NgbModal).dismissAll();
      injector.get(NgbOffcanvas).dismiss();
      const focused = document.activeElement;
      if (focused instanceof HTMLElement && node.contains(focused)) focused.blur();
    },
    act: (action) => actions.forEach((handler) => handler(action)),
    unsaved: () => injector.get(KcUnsavedInputService).state() !== null || injector.get(KcPageHoldService).working(),
    destroy: () => {
      app.destroy();
      node.remove();
    },
  };
}
