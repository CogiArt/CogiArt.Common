// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { KcShellBridgeService } from '../core';
import { KC_SHELL_LISTEN_DELAY_MS } from '../core/shell/kc-shell-bridge.constants';
import { SpeechInputController } from '../speech/input/speech-input.controller';
import { RecognisedSpeech } from '../speech/shared/recognised-speech.interface';
import { TestPhase } from '../speech/shared/test-phase.type';
import { documentWithShell, FakeShell, fakeShell } from '../testing/fake-shell.testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcBarComponent } from './kc-bar.component';

const WITHIN_MS = 4000;
const ON = '/__shell/microphone?state=on';
const OFF = '/__shell/microphone?state=off';
const NONE = '/__shell/microphone?state=none';
const REQUEST = { kc: 2, type: 'microphone', on: true, withinMs: WITHIN_MS };
const REQUEST_OFF = { ...REQUEST, on: false };

function fakeSpeech() {
  const talkMode = signal(false);
  return {
    available: signal(true),
    phase: signal<TestPhase>('idle'),
    level: signal(0),
    talkMode,
    talkModeOffered: true,
    messageKey: signal<string | null>(null),
    messageParams: signal<Readonly<Record<string, string>>>({}),
    localUnreachable: signal(false),
    consentNeeded: signal(false),
    choiceNeeded: signal(false),
    listening: signal(false),
    uncorrected: signal(false),
    transcripts: new Subject<RecognisedSpeech>(),
    lockMicrophone: vi.fn(),
    press: vi.fn(),
    follow: vi.fn((on: boolean) => {
      talkMode.set(on);
      return true;
    }),
    talk: vi.fn(),
    endTalk: vi.fn(),
    cancel: vi.fn(),
  };
}

@Component({
  selector: 'kc-bar-follow-host',
  imports: [KcBarComponent],
  template: `<kc-bar role="write" roleName="Writer" [speech]="speech()" [microphoneLocked]="locked()" [awaitingAnswer]="awaiting()" (microphonePressed)="pressed()" />`,
})
class HostComponent {
  readonly fake = fakeSpeech();
  readonly speech = signal<SpeechInputController | null>(this.fake as unknown as SpeechInputController);
  readonly locked = signal(false);
  readonly awaiting = signal(false);
  readonly pressed = vi.fn();
}

describe('KcBarComponent microphone that follows a switch', () => {
  let shell: FakeShell;
  let visibility: DocumentVisibilityState;

  const setup = (announced = true, path = '/bar', available = true) => {
    shell = fakeShell(2, true, true, undefined, undefined, undefined, undefined, undefined, announced ? true : undefined);
    (shell.view['location'] as { pathname: string }).pathname = path;
    const document = documentWithShell(shell);
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation(), { provide: DOCUMENT, useValue: document }] });
    useEnglish();
    const bridge = TestBed.inject(KcShellBridgeService);
    const fixture = TestBed.createComponent(HostComponent);
    const settle = (ms = 0): void => {
      fixture.detectChanges();
      vi.advanceTimersByTime(ms);
      fixture.detectChanges();
    };
    fixture.componentInstance.fake.available.set(available);
    bridge.start();
    settle(3 * KC_SHELL_LISTEN_DELAY_MS);
    const host = fixture.componentInstance;
    return { fixture, host, fake: host.fake, settle };
  };
  const reports = (): string[] => shell.navigations.filter((url) => url.startsWith('/__shell/microphone'));
  const show = (state: DocumentVisibilityState): void => {
    visibility = state;
    document.dispatchEvent(new Event('visibilitychange'));
  };

  beforeEach(() => {
    vi.useFakeTimers();
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  describe('telling the shell', () => {
    it('says its first state and every change', () => {
      const { fake, settle } = setup();
      settle(KC_SHELL_LISTEN_DELAY_MS);
      fake.talkMode.set(true);
      settle(KC_SHELL_LISTEN_DELAY_MS);
      fake.talkMode.set(false);
      settle(KC_SHELL_LISTEN_DELAY_MS);

      expect(reports()).toEqual([OFF, ON, OFF]);
    });

    it('sends in a task of its own and drops a change that was taken back before', () => {
      const { fake, settle, fixture } = setup();
      settle(KC_SHELL_LISTEN_DELAY_MS);
      fake.talkMode.set(true);
      fixture.detectChanges();
      expect(reports()).toEqual([OFF]);

      fake.talkMode.set(false);
      settle(KC_SHELL_LISTEN_DELAY_MS);

      expect(reports()).toEqual([OFF]);
    });

    it('takes its state back when it offers no microphone any more', () => {
      const { fake, settle } = setup();
      fake.talkMode.set(true);
      settle(KC_SHELL_LISTEN_DELAY_MS);
      fake.available.set(false);
      settle(KC_SHELL_LISTEN_DELAY_MS);

      expect(reports()).toEqual([OFF, ON, NONE]);
    });

    it('says nothing while it never offered one', () => {
      setup(true, '/bar', false);

      expect(reports()).toEqual([]);
    });

    it('sends nothing to an older shell, which would load the address', () => {
      const { fake, settle } = setup(false);
      fake.talkMode.set(true);
      settle(KC_SHELL_LISTEN_DELAY_MS);

      expect(reports()).toEqual([]);
    });

    it('sends nothing from another page than the bar', () => {
      const { fake, settle } = setup(true, '/settings');
      fake.talkMode.set(true);
      settle(KC_SHELL_LISTEN_DELAY_MS);

      expect(reports()).toEqual([]);
    });
  });

  describe('the request of the shell', () => {
    it('does what a click would do, once', () => {
      const { fake, host, settle } = setup();
      shell.post(REQUEST);
      settle();

      expect(fake.follow).toHaveBeenCalledTimes(1);
      expect(host.pressed).toHaveBeenCalledTimes(1);
      expect(fake.press).not.toHaveBeenCalled();
    });

    it('switches off as well, also while the bar is locked', () => {
      const { fake, host, settle } = setup();
      fake.talkMode.set(true);
      host.locked.set(true);
      shell.post(REQUEST_OFF);
      settle();

      expect(fake.follow).toHaveBeenCalledExactlyOnceWith(false);
    });

    it.each([REQUEST, REQUEST_OFF])('never interrupts a recording and applies only after it, within the time (%o)', (request) => {
      const { fake, settle } = setup();
      fake.phase.set('recording');
      shell.post(request);
      settle();
      expect(fake.follow).not.toHaveBeenCalled();

      fake.phase.set('idle');
      settle();

      expect(fake.follow).toHaveBeenCalledExactlyOnceWith(request.on);
    });

    it('waits for the recognition to become ready within the time', () => {
      const { fake, settle } = setup();
      fake.available.set(false);
      shell.post(REQUEST);
      settle(WITHIN_MS - 1);
      expect(fake.follow).not.toHaveBeenCalled();

      fake.available.set(true);
      settle();

      expect(fake.follow).toHaveBeenCalledTimes(1);
    });

    it('is dropped when the bar is ready only after the time', () => {
      const { fake, host, settle } = setup();
      host.speech.set(null);
      shell.post(REQUEST);
      settle(WITHIN_MS + 1);

      host.speech.set(fake as unknown as SpeechInputController);
      settle();

      expect(fake.follow).not.toHaveBeenCalled();
    });

    it.each(['locked', 'awaiting'] as const)('does nothing while the bar is %s', (guard) => {
      const { fake, host, settle } = setup();
      host[guard].set(true);
      shell.post(REQUEST);
      settle();

      expect(fake.follow).not.toHaveBeenCalled();
    });

    it('is dropped by a fold', () => {
      const { fake, settle } = setup();
      fake.available.set(false);
      shell.post(REQUEST);
      shell.post({ kc: 2, type: 'folded' });
      fake.available.set(true);
      settle();

      expect(fake.follow).not.toHaveBeenCalled();
    });

    it('is dropped when the window is hidden again', () => {
      const { fake, settle } = setup();
      fake.available.set(false);
      shell.post(REQUEST);
      show('hidden');
      show('visible');
      fake.available.set(true);
      settle();

      expect(fake.follow).not.toHaveBeenCalled();
    });

    it('waits when it arrives before the window counts as shown', () => {
      const { fake, settle } = setup();
      show('hidden');
      shell.post(REQUEST);
      settle();
      expect(fake.follow).not.toHaveBeenCalled();

      show('visible');
      settle();

      expect(fake.follow).toHaveBeenCalledTimes(1);
    });

    it('has no effect on another page than the bar', () => {
      const { fake, settle } = setup(true, '/settings');
      shell.post(REQUEST);
      settle();

      expect(fake.follow).not.toHaveBeenCalled();
    });
  });
});
