// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { CogiArtCommonConfig } from '../../core';
import { textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcSpeechLocalUnreachableHintComponent } from './kc-speech-local-unreachable-hint.component';

describe('KcSpeechLocalUnreachableHintComponent', () => {
  const render = (config: Partial<CogiArtCommonConfig> = {}): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [KcSpeechLocalUnreachableHintComponent],
      providers: [kcTestConfig(config), kcTestTranslation()],
    });
    useEnglish();
    const fixture = TestBed.createComponent(KcSpeechLocalUnreachableHintComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('says the local speech service of the app is not reachable and that a cloud model can be chosen, never that it switches', () => {
    const text = textOf(render().querySelector('[role="status"]'));

    expect(text).toContain('TestApp');
    expect(text).toMatch(/local speech service/i);
    expect(text).toMatch(/cloud model/i);
    expect(text).not.toMatch(/automatic|switched to|falls back/i);
  });

  it('offers a button that opens the speech settings when the app gives the opener', () => {
    const openSpeechSettings = vi.fn();
    const button = render({ openSpeechSettings }).querySelector<HTMLButtonElement>('button');

    expect(textOf(button)).toBe('Choose model');
    button?.click();

    expect(openSpeechSettings).toHaveBeenCalledTimes(1);
  });

  it('is text only when the app gives no opener', () => {
    const host = render();

    expect(host.querySelector('button')).toBeNull();
    expect(textOf(host)).not.toBe('');
  });
});
