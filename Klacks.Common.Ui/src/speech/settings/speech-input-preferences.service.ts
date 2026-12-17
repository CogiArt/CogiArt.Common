// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speech input preferences of this browser (per device, never on the server): the pause that ends a recording of the
 * speech input by itself, and the talk mode (holding the space bar talks; off by default). Both are read once from the preference
 * store (keys speech-pause-ms and talk-mode under the app's prefix) and written back at once on every change, so the settings cards
 * and the microphone of the app's input bar always agree. switchTalkMode asks for the microphone once before it switches the talk
 * mode on, so the permission dialog never appears while the key is held, and answers what the microphone said; refused, it stays
 * off.
 * @param pauseMs - The pause in milliseconds (500 to 3000, default 1000)
 * @param talkMode - The talk mode is on
 * @param on - The switch as the owner set it
 */
import { inject, Injectable, signal } from '@angular/core';
import { KcStorageKey, PreferenceStorageService } from '../../core';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { MicrophoneProbe } from '../shared/microphone-probe.type';
import { clampPauseMs, pauseMsOf, talkModeOf, talkModeValue } from '../shared/speech-input-preferences.helper';

const MICROPHONE_ALLOWED: MicrophoneProbe = 'ok';
const PAUSE_KEY: KcStorageKey = 'speech-pause-ms';
const TALK_MODE_KEY: KcStorageKey = 'talk-mode';

@Injectable({ providedIn: 'root' })
export class SpeechInputPreferencesService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly access = inject(MicrophoneAccessService);
  private readonly pause = signal(pauseMsOf(this.storage.read(PAUSE_KEY)));
  private readonly talkModeOn = signal(talkModeOf(this.storage.read(TALK_MODE_KEY)));
  private talkRun = 0;

  readonly pauseMs = this.pause.asReadonly();
  readonly talkMode = this.talkModeOn.asReadonly();

  setPauseMs(value: number): void {
    const pauseMs = clampPauseMs(value);
    this.pause.set(pauseMs);
    this.storage.write(PAUSE_KEY, `${pauseMs}`);
  }

  async switchTalkMode(on: boolean): Promise<MicrophoneProbe> {
    const run = ++this.talkRun;
    const answer = on ? await this.access.probe(null) : MICROPHONE_ALLOWED;
    if (run !== this.talkRun) return MICROPHONE_ALLOWED;
    const next = on && answer === MICROPHONE_ALLOWED;
    this.talkModeOn.set(next);
    this.storage.write(TALK_MODE_KEY, talkModeValue(next));
    return answer;
  }
}
