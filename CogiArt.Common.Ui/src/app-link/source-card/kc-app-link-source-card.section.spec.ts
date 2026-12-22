// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, signal, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcLlmSettingsSectionComponent } from '../../llm/page/kc-llm-settings-section/kc-llm-settings-section.component';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { providerOf } from '../../testing/llm-settings.testing';
import { KcAppLinkSourceCardComponent } from './kc-app-link-source-card.component';

const SHARED = providerOf({ providerId: 'openai', providerName: 'OpenAI', isShared: true });
const NONE = { state: 0, sourceName: null, sourceAddress: null, lastCheckUtc: null, lastSuccessUtc: null, problem: 0, notes: null };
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

@Component({
  selector: 'kc-leading-ai-page',
  imports: [KcLlmSettingsSectionComponent, KcAppLinkSourceCardComponent],
  template: `<kc-llm-settings-section>
    @if (linked()) {
      <kc-app-link-source-card kcBeforeProviders />
    }
  </kc-llm-settings-section>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class LeadingPageComponent {
  readonly linked = signal(true);
}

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

  const emptyPage = async <T>(component: Type<T>, http: HttpTestingController): Promise<{ fixture: ComponentFixture<T>; warning: () => string }> => {
    const fixture = TestBed.createComponent(component);
    fixture.detectChanges();
    http.match({ method: 'GET', url: '/api/app-link/source' }).forEach((request) => request.flush(NONE));
    http.expectOne('/api/llm/providers').flush([]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/llm/tasks').flush([]);
    await settle(fixture);
    return { fixture, warning: () => textOf((fixture.nativeElement as HTMLElement).querySelector('.readiness-warning')) };
  };

  it('points an empty AI page to the card of the other app, by its title', async () => {
    const http = setUp();
    const { warning } = await emptyPage(LeadingPageComponent, http);

    expect(warning()).toContain('there is no AI model yet');
    expect(warning()).toContain('Settings from another app');
    expect(warning()).not.toContain('star');
  });

  it('says honestly that there is no model when the page has no such card', async () => {
    const http = setUp();
    const { warning } = await emptyPage(PlainPageComponent, http);

    expect(warning()).toContain('there is no AI model yet');
    expect(warning()).not.toContain('Settings from another app');
    expect(warning()).not.toContain('star');
  });

  it('stops pointing to the card once the app takes it away', async () => {
    const http = setUp();
    const { fixture, warning } = await emptyPage(LeadingPageComponent, http);

    fixture.componentInstance.linked.set(false);
    await settle(fixture);

    expect(warning()).not.toContain('Settings from another app');
  });

  it('puts the marked card before the providers', async () => {
    const http = setUp();
    const { fixture } = await emptyPage(LeadingPageComponent, http);

    const first = (fixture.nativeElement as HTMLElement).querySelector('.container-profilline > :first-child');
    expect(first?.tagName.toLowerCase()).toBe('kc-app-link-source-card');
  });

  it('sends no app-link request without the card', async () => {
    const http = setUp();
    const fixture = TestBed.createComponent(PlainPageComponent);
    await settle(fixture);

    expect(http.match((request) => request.url.includes('app-link'))).toEqual([]);
  });
});
