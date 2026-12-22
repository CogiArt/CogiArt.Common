// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcLlmSettingsSectionComponent } from '../../llm/page/kc-llm-settings-section/kc-llm-settings-section.component';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { providerOf } from '../../testing/llm-settings.testing';
import { KcAppLinkSourceCardComponent } from './kc-app-link-source-card.component';

const SHARED = providerOf({ providerId: 'openai', providerName: 'OpenAI', isShared: true });
const ACTIVE = { state: 2, sourceName: 'Hub', sourceAddress: 'https://hub.example.com', lastCheckUtc: null, lastSuccessUtc: null, problem: 0, notes: null };

@Component({
  selector: 'kc-linked-ai-page',
  imports: [KcLlmSettingsSectionComponent, KcAppLinkSourceCardComponent],
  template: '<kc-llm-settings-section><kc-app-link-source-card /></kc-llm-settings-section>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class LinkedPageComponent {}

@Component({
  selector: 'kc-unlinked-ai-page',
  imports: [KcLlmSettingsSectionComponent],
  template: '<kc-llm-settings-section />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class PlainPageComponent {}

describe('kc-app-link-source-card inside the AI section', () => {
  const setUp = (): HttpTestingController => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    return TestBed.inject(HttpTestingController);
  };

  afterEach(() => TestBed.resetTestingModule());

  it('tells the providers card which app manages the shared providers', async () => {
    const http = setUp();
    const fixture = TestBed.createComponent(LinkedPageComponent);
    const answerLists = async (): Promise<void> => {
      http.match('/api/llm/providers').filter((request) => !request.cancelled).forEach((request) => request.flush([SHARED]));
      http.match('/api/llm/models').filter((request) => !request.cancelled).forEach((request) => request.flush([]));
      http.match('/api/llm/tasks').filter((request) => !request.cancelled).forEach((request) => request.flush([]));
      await settle(fixture);
    };
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: '/api/app-link/source' }).flush(ACTIVE);
    await settle(fixture);
    http.expectOne('/api/app-link/source/refresh').flush(ACTIVE);
    await settle(fixture);
    await answerLists();
    await answerLists();

    expect(textOf((fixture.nativeElement as HTMLElement).querySelector('.managed-note'))).toBe('Managed in Hub');
  });

  it('sends no app-link request without the card', async () => {
    const http = setUp();
    const fixture = TestBed.createComponent(PlainPageComponent);
    await settle(fixture);

    expect(http.match((request) => request.url.includes('app-link'))).toEqual([]);
  });
});
