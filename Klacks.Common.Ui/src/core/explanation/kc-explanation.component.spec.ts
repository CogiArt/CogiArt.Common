// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChangeDetectionStrategy, Component, input, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PreferenceStorageService } from '../preference-storage.service';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KcExplanationComponent } from './kc-explanation.component';

const TEXT = 'TestApp sends mail texts to the AI provider. Notes without AI still appear.';

@Component({
  selector: 'kc-probe-extras',
  template: '<button type="button" class="probe-extras" [attr.data-topic]="topic()" [attr.data-text]="text()" [attr.aria-describedby]="describedBy()">x</button>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class ProbeExtrasComponent {
  readonly topic = input<string | null>(null);
  readonly text = input<string | null>(null);
  readonly describedBy = input<string | null>(null);
}

describe('KcExplanationComponent', () => {
  let fixture: ComponentFixture<KcExplanationComponent>;

  const setup = (stored: string | null, explanationExtras?: Type<unknown>, explainTopic: string | null = 'vault'): void => {
    TestBed.configureTestingModule({
      imports: [KcExplanationComponent],
      providers: [
        kcTestConfig(explanationExtras ? { explanationExtras } : {}),
        { provide: PreferenceStorageService, useValue: { read: () => stored, write: vi.fn() } },
      ],
    });
    fixture = TestBed.createComponent(KcExplanationComponent);
    fixture.componentRef.setInput('explanationId', 'ai-intro');
    fixture.componentRef.setInput('title', 'What goes to the AI provider');
    fixture.componentRef.setInput('text', TEXT);
    fixture.componentRef.setInput('explainTopic', explainTopic);
    fixture.detectChanges();
  };
  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const toggle = (): HTMLButtonElement => element().querySelector('.explanation-toggle') as HTMLButtonElement;
  const body = (): HTMLElement => element().querySelector('#ai-intro') as HTMLElement;

  afterEach(() => TestBed.resetTestingModule());

  it('starts closed: the title is shown, the text is in the page but hidden', () => {
    setup(null);

    expect(toggle().textContent?.trim()).toBe('What goes to the AI provider');
    expect(toggle().getAttribute('aria-expanded')).toBe('false');
    expect(toggle().getAttribute('aria-controls')).toBe('ai-intro');
    expect(body().hidden).toBe(true);
    expect(body().textContent).toBe(TEXT);
  });

  it('opens and closes on a click on the title', () => {
    setup(null);

    toggle().click();
    fixture.detectChanges();
    expect(body().hidden).toBe(false);
    expect(toggle().getAttribute('aria-expanded')).toBe('true');

    toggle().click();
    fixture.detectChanges();
    expect(body().hidden).toBe(true);
  });

  it('starts open when the owner opened it before', () => {
    setup('ai-intro');

    expect(body().hidden).toBe(false);
  });

  it('kc_explanation_renders_without_extras_and_passes_topic_and_text_to_extras', () => {
    setup(null);
    expect(element().querySelector('.explanation-head')?.children.length).toBe(1);
    TestBed.resetTestingModule();

    setup(null, ProbeExtrasComponent);

    const extras = element().querySelector('.explanation-head .probe-extras') as HTMLButtonElement;
    expect(extras.getAttribute('data-topic')).toBe('vault');
    expect(extras.getAttribute('data-text')).toBe(TEXT);
    expect(extras.getAttribute('aria-describedby')).toBe('ai-intro');
  });

  it('hands a null topic to the extras where no topic fits', () => {
    setup(null, ProbeExtrasComponent, null);

    expect((element().querySelector('.probe-extras') as HTMLButtonElement).hasAttribute('data-topic')).toBe(false);
  });
});
