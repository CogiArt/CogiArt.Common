// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom, of } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { SpeechAnswerEvent, SpeechInputController, SpeechOutputController } from '@cogiart/common/speech';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { SpeechInputBarComponent } from './speech-input-bar.component';

const MIN_SENTENCE_CHARS = 24;
const STATUS = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' };
const VOICE = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };

describe('SpeechInputBarComponent', () => {
  let fixture: ComponentFixture<SpeechInputBarComponent>;
  let output: SpeechOutputController;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const button = (id: string): HTMLButtonElement | null => element().querySelector<HTMLButtonElement>(`#${id}`);

  const render = async (voice: object = VOICE, status: object = STATUS): Promise<void> => {
    await firstValueFrom(TestBed.inject(TranslateService).use('en'));
    fixture = TestBed.createComponent(SpeechInputBarComponent);
    fixture.detectChanges();
    const backend = TestBed.inject(HttpTestingController);
    for (const request of backend.match('/api/speech/status')) request.flush(status);
    for (const request of backend.match('/api/speech/voice')) request.flush(voice);
    await fixture.whenStable();
    fixture.detectChanges();
  };

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [SpeechInputBarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideCogiArtCommon({
          storagePrefix: DEMO_STORAGE_PREFIX,
          appName: DEMO_APP_NAME,
          supportedLanguages: UI_LANGUAGES,
          notifier: new DemoNotifier(),
          openSpeechSettings: () => undefined,
        }),
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) } }),
        ),
      ],
    });
    output = TestBed.inject(SpeechOutputController);
  });

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
  });

  it('demo_answer_prepares_in_the_click_then_streams_begin_three_sentences_and_end', async () => {
    await render();
    const calls: string[] = [];
    const events: SpeechAnswerEvent[] = [];
    vi.spyOn(output, 'prepare').mockImplementation(() => calls.push('prepare'));
    vi.spyOn(output, 'answer').mockImplementation((event) => {
      calls.push(event.kind);
      events.push(event);
    });

    button('demo-voice-answer')?.click();

    expect(calls).toEqual(['prepare', 'begin', 'text', 'text', 'text', 'end']);
    const texts = events.flatMap((event) => (event.kind === 'text' ? [event.text] : []));
    for (const text of texts) expect(text.trim().length).toBeGreaterThan(MIN_SENTENCE_CHARS);
    expect(texts.join('')).not.toMatch(/demo\.speech\./);
  });

  it('mute_button_shows_the_spoken_replies_switch_and_turns_it_over', async () => {
    await render();
    const setMuted = vi.spyOn(output, 'setMuted').mockReturnValue(of({ errorKey: null, sessionEnded: false }));

    const mute = button('demo-voice-mute');
    expect(mute?.getAttribute('aria-pressed')).toBe('false');
    expect(mute?.textContent?.trim()).toBe('Spoken replies on');
    mute?.click();

    expect(setMuted).toHaveBeenCalledWith(true);
  });

  it('mute_button_says_off_when_spoken_replies_are_off', async () => {
    await render({ ...VOICE, spokenReplies: false });

    expect(button('demo-voice-mute')?.getAttribute('aria-pressed')).toBe('true');
    expect(button('demo-voice-mute')?.textContent?.trim()).toBe('Spoken replies off');
  });

  it('stop_button_is_there_only_while_the_voice_speaks', async () => {
    await render();

    expect(button('demo-voice-stop')).toBeNull();
  });

  it('field_is_the_library_bar_field_where_holding_space_talks_and_enter_sends', async () => {
    localStorage.setItem(`${DEMO_STORAGE_PREFIX}talk-mode`, 'on');
    await render();
    const controller = fixture.debugElement.injector.get(SpeechInputController);
    const talk = vi.spyOn(controller, 'talk').mockImplementation(() => undefined);
    const field = element().querySelector<HTMLTextAreaElement>('kc-bar textarea#demo-speech-input');
    expect(field).not.toBeNull();
    field?.focus();

    const space = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });
    field?.dispatchEvent(space);

    expect(space.defaultPrevented).toBe(true);
    expect(talk).toHaveBeenCalledTimes(1);
  });

  it('enter_sends_the_text_and_the_sent_line_shows_it_with_its_origin', async () => {
    await render();
    const field = element().querySelector<HTMLTextAreaElement>('textarea#demo-speech-input');
    field?.focus();
    field?.dispatchEvent(new InputEvent('beforeinput', { inputType: 'insertText', data: 'hello', bubbles: true, cancelable: true }));
    field!.value = 'hello';
    field?.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: 'hello', bubbles: true }));
    fixture.detectChanges();

    const enter = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true });
    field?.dispatchEvent(enter);
    fixture.detectChanges();

    expect(enter.defaultPrevented).toBe(true);
    const sent = element().querySelector('#demo-speech-sent .demo-speech-run');
    expect(sent?.textContent).toBe('hello');
    expect(sent?.getAttribute('data-origin')).toBe('Typed');
    expect(field?.value).toBe('');
  });

  it('local_speech_service_not_reachable_shows_the_library_hint_with_the_model_choice', async () => {
    await render(VOICE, { engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'Ready' });

    element().querySelector<HTMLButtonElement>('.kc-bar-microphone')?.click();
    fixture.detectChanges();

    const hint = element().querySelector('kc-speech-local-unreachable-hint');
    expect(hint?.textContent).toContain('speech recognition is not answering');
    expect(hint?.querySelector('button')).not.toBeNull();
  });

  it('no_hint_while_the_recognition_is_ready', async () => {
    await render();

    expect(element().querySelector('kc-speech-local-unreachable-hint')).toBeNull();
  });
});
