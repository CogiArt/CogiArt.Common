// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';
import { KcOwnPageNoteComponent } from './kc-own-page-note.component';

describe('KcOwnPageNoteComponent', () => {
  const show = (ownAddress: string | undefined): HTMLElement => {
    TestBed.configureTestingModule({
      imports: [KcOwnPageNoteComponent],
      providers: [kcTestTranslation(), { provide: KC_FRAME_OUTSIDE, useValue: { ownAddress } }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(KcOwnPageNoteComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('leads to the settings at the address the frame named, in a window of its own', () => {
    const link = show('http://localhost:5100').querySelector('a');

    expect(link?.getAttribute('href')).toBe('http://localhost:5100/settings');
    expect(link?.rel).toBe('noopener noreferrer');
  });

  it.each([undefined, 'javascript:alert(1)//'])('shows only the sentence for the address %s', (address) => {
    const host = show(address);

    expect(host.querySelector('a')).toBeNull();
    expect(host.textContent?.trim()).not.toBe('');
  });
});
