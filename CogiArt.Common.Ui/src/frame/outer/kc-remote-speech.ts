// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stands where kc-bar expects a speech controller, in a bar a frame draws: it shows what the app's controller reports and passes
 * the person's presses on. It hears nothing and records nothing itself.
 */
import { computed, Signal } from '@angular/core';
import { Subject } from 'rxjs';
import type { SpeechInputController } from '../../speech/input/speech-input.controller';
import type { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import type { KcFrameBarSpeech, KcFrameBarState } from '../../bar/remote/kc-frame-bar.interface';

type SpeechCommand = 'microphone' | 'talk' | 'endTalk' | 'cancelTalk' | 'barHidden' | 'barShown';

export function kcRemoteSpeech(state: Signal<KcFrameBarState | null>, tell: (command: SpeechCommand) => void): SpeechInputController {
  const read = <K extends keyof KcFrameBarSpeech>(key: K, otherwise: KcFrameBarSpeech[K]) => computed(() => state()?.speech?.[key] ?? otherwise);
  return {
    phase: read('phase', 'idle'),
    level: read('level', 0),
    available: read('available', false),
    localUnreachable: read('localUnreachable', false),
    consentNeeded: read('consentNeeded', false),
    choiceNeeded: read('choiceNeeded', false),
    talkMode: read('talkMode', false),
    listening: read('listening', false),
    uncorrected: read('uncorrected', false),
    messageKey: read('messageKey', null),
    messageParams: read('messageParams', {}),
    barUnseen: computed(() => state()?.speech?.barUnseen === true),
    conversationRuns: computed(() => state()?.speech?.conversation === true),
    get talkModeOffered() {
      return state()?.speech?.talkModeOffered === true;
    },
    transcripts: new Subject<RecognisedSpeech>(),
    press: () => tell('microphone'),
    toggle: () => tell('microphone'),
    talk: () => tell('talk'),
    endTalk: () => tell('endTalk'),
    cancel: () => tell('cancelTalk'),
    endForHiddenBar: () => tell('barHidden'),
    barShown: () => tell('barShown'),
    lockMicrophone: () => undefined,
    follow: () => false,
    refresh: () => undefined,
  } as unknown as SpeechInputController;
}
