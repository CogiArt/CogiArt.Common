// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcLinkedProfileCardComponent } from './kc-linked-profile-card.component';

const URL = '/api/app-link/source';

describe('KcLinkedProfileCardComponent', () => {
  let fixture: ComponentFixture<KcLinkedProfileCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (status: object): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLinkedProfileCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcLinkedProfileCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(URL).flush(status);
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('shows the name and the picture of the source', async () => {
    await open({ state: 'Active', profileName: 'Alex Example', pictureVersion: 'v1' });

    expect(textOf(host.querySelector('.name'))).toBe('Alex Example');
    expect(host.querySelector('img')?.getAttribute('src')).toBe('/api/app-link/source/picture?v=v1');
  });

  it('shows nothing when nothing comes from a source', async () => {
    await open({ state: 'NotConnected' });

    expect(host.querySelector('.card')).toBeNull();
  });
});
