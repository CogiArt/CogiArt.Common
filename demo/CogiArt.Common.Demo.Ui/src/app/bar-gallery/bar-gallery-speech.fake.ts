// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A speech controller stand-in for the gallery page: it only answers what the bar reads and never records. Without the hint the recognition is available; with the hint the local speech service does not answer, so the bar draws its microphone locked with the hint popover.
 * @param unreachable - True for the hint state (recognition unavailable, local speech service unreachable)
 */
import { signal } from '@angular/core';
import { Subject } from 'rxjs';
import { SpeechInputController } from '@cogiart/common/speech';
import { BAR_GALLERY_IDLE_PHASE } from './bar-gallery.constants';

export function createBarGallerySpeech(unreachable: boolean): SpeechInputController {
  const fake = {
    available: signal(!unreachable),
    phase: signal(BAR_GALLERY_IDLE_PHASE),
    level: signal(0),
    talkMode: signal(false),
    talkModeOffered: true,
    messageKey: signal<string | null>(null),
    messageParams: signal<Readonly<Record<string, string>>>({}),
    localUnreachable: signal(unreachable),
    consentNeeded: signal(false),
    choiceNeeded: signal(false),
    listening: signal(false),
    uncorrected: signal(false),
    transcripts: new Subject(),
    press: () => undefined,
    talk: () => undefined,
    endTalk: () => undefined,
    lockMicrophone: () => undefined,
    cancel: () => undefined,
  };
  return fake as unknown as SpeechInputController;
}
