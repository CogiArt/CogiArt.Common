// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KcLinkedPictureService } from './kc-linked-picture.service';

describe('KcLinkedPictureService', () => {
  const setup = () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    return { service: TestBed.inject(KcLinkedPictureService), http: TestBed.inject(HttpTestingController) };
  };
  const answer = (http: HttpTestingController, body: object) => http.expectOne('/api/app-link/source').flush(body);

  it('has no address before a status was read', () => {
    expect(setup().service.url()).toBe('');
  });

  it('points at the copy with its version, so a new picture is fetched again', () => {
    const { service, http } = setup();

    service.load();
    answer(http, { picture: 'Present', pictureVersion: 'a b' });

    expect(service.url()).toBe('/api/app-link/source/picture?v=a%20b');
  });

  it.each(['None', 'ReconnectNeeded'])('has no address for %s', (picture) => {
    const { service, http } = setup();
    service.load();
    answer(http, { picture: 'Present', pictureVersion: 'one' });

    service.load();
    answer(http, { picture, pictureVersion: null });

    expect(service.url()).toBe('');
  });

  it('keeps what it has when the status cannot be read', () => {
    const { service, http } = setup();
    service.load();
    answer(http, { picture: 'Present', pictureVersion: 'one' });

    service.load();
    http.expectOne('/api/app-link/source').flush(null, { status: 503, statusText: 'Unavailable' });

    expect(service.url()).toContain('?v=one');
  });
});
