// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcOwnPageNoteComponent } from './kc-own-page-note.component';

describe('KcOwnPageNoteComponent', () => {
  let fixture: ComponentFixture<KcOwnPageNoteComponent>;

  const link = (): HTMLAnchorElement | null => (fixture.nativeElement as HTMLElement).querySelector('a');

  const answer = (returnOrigin: string | null): void => {
    TestBed.configureTestingModule({ imports: [KcOwnPageNoteComponent], providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(KcOwnPageNoteComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/app-link/sign-in/source').flush({ returnOrigin });
    fixture.detectChanges();
  };

  it('leads to the settings at the address the server named, in a window of its own', () => {
    answer('http://localhost:5100');

    expect(link()?.getAttribute('href')).toBe('http://localhost:5100/settings');
    expect(link()?.rel).toBe('noopener noreferrer');
  });

  it.each([null, 'javascript:alert(1)//'])('shows only the sentence for the address %s', (origin) => {
    answer(origin);

    expect(link()).toBeNull();
    expect((fixture.nativeElement as HTMLElement).textContent?.trim()).not.toBe('');
  });
});
