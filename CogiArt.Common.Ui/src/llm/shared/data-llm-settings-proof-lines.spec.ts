// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_OWN_PROOF_ACTION } from '../../auth/own-proof/kc-own-proof-action.token';
import { KC_API_BASE } from '../../core';
import { DataLlmSettingsService } from './data-llm-settings.service';

const LOSE = 'ai-settings.provider.apps-lose-it';

describe('what the proof dialog says before a provider or its key goes', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), { provide: KC_API_BASE, useValue: '/api' }] }));

  const lines = (method: string): readonly string[] | undefined =>
    TestBed.inject(HttpTestingController).expectOne((request) => request.method === method).request.context.get(KC_OWN_PROOF_ACTION)?.lines;
  const service = () => TestBed.inject(DataLlmSettingsService);
  const change = { clearApiKey: true, requiresApiKey: true, priority: 1, isEnabled: false };

  it('says before a removal asked by the proof alone what goes with it and who loses it', () => {
    service().deleteProvider('cloud', 'Cloud').subscribe();

    expect(lines('DELETE')).toEqual(['ai-settings.provider.delete-with-models', LOSE]);
  });

  it('adds nothing where a question came before', () => {
    service().deleteProvider('cloud').subscribe();

    expect(lines('DELETE')).toEqual([]);
  });

  it.each([
    [true, [LOSE]],
    [false, []],
  ])('says who loses the provider when a change takes a shared key away: %s', (removes, expected) => {
    service().updateProvider('cloud', change, removes).subscribe();

    expect(lines('PUT')).toEqual(expected);
  });
});
