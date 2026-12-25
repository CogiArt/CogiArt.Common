// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EVENT_MANAGER_PLUGINS, Title } from '@angular/platform-browser';
import { KcFrontEventsPlugin } from './kc-front-events.plugin';
import { KcFrontTitle } from './kc-front-title';
import { KcFrontService } from './kc-front.service';
import { kcFrameUrl } from './kc-start-app';

@Component({ selector: 'kc-keys-stub', template: '', host: { '(document:keydown)': 'downs = downs + 1', '(document:keyup)': 'ups = ups + 1' } })
class KeysComponent {
  downs = 0;
  ups = 0;
}

describe('an app in a frame', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [
        { provide: EVENT_MANAGER_PLUGINS, useClass: KcFrontEventsPlugin, multi: true },
        { provide: Title, useClass: KcFrontTitle },
      ],
    }),
  );

  it('hears key presses only while it is in front, a released key always', () => {
    const fixture = TestBed.createComponent(KeysComponent);
    const press = (): void => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key: ' ' }));
      document.dispatchEvent(new KeyboardEvent('keyup', { key: ' ' }));
    };
    press();
    TestBed.inject(KcFrontService).set(false);
    press();
    expect([fixture.componentInstance.downs, fixture.componentInstance.ups]).toEqual([1, 2]);
  });

  it('sets the window title only while it is in front, and again on its return', () => {
    const front = TestBed.inject(KcFrontService);
    const title = TestBed.inject(Title);
    title.setTitle('Mine');
    front.set(false);
    document.title = 'Other';
    title.setTitle('Mine, later');
    TestBed.tick();
    expect(document.title).toBe('Other');
    front.set(true);
    TestBed.tick();
    expect(document.title).toBe('Mine, later');
  });

  it('asks its server and its files under the addresses the frame gave it', () => {
    const start = { apiBase: '/notes/api', assetBase: '/notes/' };
    expect(kcFrameUrl('/api/session', start)).toBe('/notes/api/session');
    expect(kcFrameUrl('./assets/i18n/de.json', start)).toBe('/notes/assets/i18n/de.json');
    expect(kcFrameUrl('/apiary', start)).toBe('/apiary');
    expect(kcFrameUrl('https://example.org/api/x', start)).toBe('https://example.org/api/x');
  });
});
