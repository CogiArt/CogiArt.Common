// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '../../frame/outside/kc-frame-outside.token';
import { kcLlmWindowAsker } from './llm-window-asker.helper';

describe('the asker for the small window', () => {
  const confirm = vi.fn<KcFrameOutside['confirm']>(() => Promise.resolve());
  const open = vi.spyOn(window, 'open').mockImplementation(() => null);

  const asker = () => {
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { confirm, ownAddress: 'https://house.example' } }] });
    return TestBed.runInInjectionContext(() => kcLlmWindowAsker(document.createElement('div')));
  };

  beforeEach(() => vi.clearAllMocks());

  it('asks for the window of the step and reads again once it is gone', async () => {
    const reload = vi.fn();

    asker()('home', 'provider-edit', 'other', reload);
    await Promise.resolve();

    expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'provider-edit', ref: 'other' });
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('asks once for two quick clicks, and again after the window is gone', async () => {
    const ask = asker();

    ask('home', 'speech-setting', 'agree-recognition', vi.fn());
    ask('home', 'speech-setting', 'agree-recognition', vi.fn());
    expect(confirm).toHaveBeenCalledTimes(1);
    await new Promise((resolve) => setTimeout(resolve));
    ask('home', 'speech-setting', 'agree-recognition', vi.fn());

    expect(confirm).toHaveBeenCalledTimes(2);
  });

  it('opens the own page for a reference the window cannot be asked with', () => {
    asker()('home', 'provider-edit', 'a name with spaces', vi.fn());

    expect(confirm).not.toHaveBeenCalled();
    expect(open).toHaveBeenCalledWith('https://house.example/settings', '_blank', 'noopener');
  });
});
