// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_SPEECH_SETTINGS_OPENER } from '@cogiart/common/core';
import { appConfig } from './app.config';
import { DEMO_SPEECH_SETTINGS_CARD_ID } from './demo.constants';

describe('demo speech settings opener', () => {
  afterEach(() => {
    document.getElementById(DEMO_SPEECH_SETTINGS_CARD_ID)?.remove();
    TestBed.resetTestingModule();
  });

  it('is the app hook of the library and scrolls the speech settings card into view and focuses it', () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers] });
    const card = document.createElement('section');
    card.id = DEMO_SPEECH_SETTINGS_CARD_ID;
    document.body.appendChild(card);
    const scroll = vi.fn();
    card.scrollIntoView = scroll;

    TestBed.inject(KC_SPEECH_SETTINGS_OPENER)();

    expect(scroll).toHaveBeenCalledTimes(1);
    expect(document.activeElement).toBe(card);
  });
});
