// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NEVER } from 'rxjs';
import { KC_WAIT } from '../../core';
import { installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { SpeechSettingsCardComponent } from '../settings/speech-settings-card.component';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { SpeechStatus } from '../shared/speech-status.interface';
import { VoiceStatus } from '../shared/voice-status.interface';
import { SpeechVoiceCardComponent } from '../voice/speech-voice-card.component';
import { KcSpeechOutageComponent } from './kc-speech-outage.component';

const STORED: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: true,
  cleanup: false,
  cleanupService: 'NotConfigured',
  cleanupOftenSlow: false,
  recognitionModel: 'parakeet-tdt-0.6b-v3-int8',
  usableCloudModels: [],
};
const INPUT_READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' };
const INPUT_DOWN: SpeechStatus = { engine: 'LocalStt', ready: false, reason: 'Unreachable', chosenModel: 'FailedWillRetry' };
const VOICE_READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const VOICE_DOWN: VoiceStatus = { ...VOICE_READY, ready: false, reason: 'Unreachable' };

@Component({
  selector: 'kc-test-speech-host',
  imports: [KcSpeechOutageComponent, SpeechSettingsCardComponent, SpeechVoiceCardComponent],
  template: `@if (banner()) {
      <kc-speech-outage />
    }
    <kc-speech-settings-card />
    <kc-speech-voice-card />`,
})
class SpeechHostComponent {
  readonly banner = signal(true);
}

describe('KcSpeechOutageComponent', () => {
  let fixture: ComponentFixture<SpeechHostComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (input: SpeechStatus, voice: VoiceStatus, banner = true): Promise<void> => {
    installAudio();
    TestBed.configureTestingModule({
      imports: [SpeechHostComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation(), { provide: KC_WAIT, useValue: () => NEVER }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechHostComponent);
    fixture.componentInstance.banner.set(banner);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.match('/api/speech/settings').forEach((request) => request.flush(STORED));
    http.expectOne('/api/speech/status').flush(input);
    http.expectOne('/api/speech/voice').flush(voice);
    await settle(fixture);
  };

  const headline = (): string => textOf(host.querySelector('kc-speech-outage .outage-text'));
  const details = (): string => textOf(host.querySelector('kc-speech-outage details'));
  const text = (id: string): string => textOf(host.querySelector(`#${id}`));

  afterEach(() => {
    removeAudio();
    TestBed.resetTestingModule();
  });

  it('says nothing while everything works', async () => {
    await create(INPUT_READY, VOICE_READY);

    expect(host.querySelector('kc-speech-outage .outage')).toBeNull();
    expect(text('kc-voice-status')).toContain('The voice is ready.');
  });

  it('tells an outage of both once, with the reasons folded, and the cards only point to it', async () => {
    await create(INPUT_DOWN, VOICE_DOWN);

    expect(headline()).toBe('Dictation and reading aloud do not work right now: the speech service is not ready.');
    expect(host.querySelector<HTMLDetailsElement>('kc-speech-outage details')?.open).toBe(false);
    expect(details()).toContain('Speech recognition is not running: the speech service of TestApp does not answer.');
    expect(details()).toContain('The speech models are not there yet');
    expect(details()).toContain('Speech output is not running: the speech service of TestApp does not answer.');
    expect(text('kc-speech-status')).toBe('Not ready, see the message above.');
    expect(text('kc-voice-status')).toBe('Not ready, see the message above.');
    expect(text('kc-speech-model-state')).toBe('');
  });

  it.each([
    [INPUT_DOWN, VOICE_READY, 'Dictation does not work right now: the speech service is not ready.'],
    [INPUT_READY, VOICE_DOWN, 'Reading aloud does not work right now: the speech service is not ready.'],
  ])('names only what is affected', async (input, voice, expected) => {
    await create(input, voice);

    expect(headline()).toBe(expected);
  });

  it('leaves the cards as they are in an app without the message', async () => {
    await create(INPUT_DOWN, VOICE_DOWN, false);

    expect(text('kc-speech-status')).toContain('Speech recognition is not running: the speech service of TestApp does not answer.');
    expect(text('kc-voice-status')).toContain('Speech output is not running: the speech service of TestApp does not answer.');
    expect(text('kc-speech-model-state')).toContain('The speech models are not there yet');
  });
});
