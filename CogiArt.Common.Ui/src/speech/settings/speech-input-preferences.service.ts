// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speech input preferences of this browser (per device, never on the server): the pause that ends a recording of the
 * speech input by itself, the switch for speech interruption (speaking over a spoken reply stops it and starts a recording; off by
 * default), and the talk mode (holding the space bar talks; off by default). All are read once from the preference store (keys
 * speech-pause-ms, barge-in and talk-mode under the app's prefix) and written back at once on every change, so the settings cards
 * and the microphone of the app's input bar always agree. switchBargeIn asks for the microphone once before it switches speech
 * interruption on (the listening never asks during a reply) and answers whether the switch is on; refused, it stays off.
 * switchTalkMode does the same for the talk mode, so the permission dialog never appears while the key is held, and answers what
 * the microphone said.
 * @param pauseMs - The pause in milliseconds (500 to 3000, default 1000)
 * @param bargeIn - Speech interruption is on
 * @param talkMode - The talk mode is on
 * @param on - The switch as the owner set it
 */
import { inject, Injectable, signal } from '@angular/core';
import { KcStorageKey, PreferenceStorageService } from '../../core';
import { MicrophoneAccessService } from '../media/microphone-access.service';
import { MicrophoneProbe } from '../shared/microphone-probe.type';
import { bargeInOf, bargeInValue, clampPauseMs, pauseMsOf, talkModeOf, talkModeValue } from '../shared/speech-input-preferences.helper';

const MICROPHONE_ALLOWED: MicrophoneProbe = 'ok';
const PAUSE_KEY: KcStorageKey = 'speech-pause-ms';
const TALK_MODE_KEY: KcStorageKey = 'talk-mode';
const BARGE_IN_KEY: KcStorageKey = 'barge-in';

@Injectable({ providedIn: 'root' })
export class SpeechInputPreferencesService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly access = inject(MicrophoneAccessService);
  private readonly pause = signal(pauseMsOf(this.storage.read(PAUSE_KEY)));
  private readonly bargeInOn = signal(bargeInOf(this.storage.read(BARGE_IN_KEY)));
  private readonly talkModeOn = signal(talkModeOf(this.storage.read(TALK_MODE_KEY)));
  private switchRun = 0;
  private talkRun = 0;

  readonly pauseMs = this.pause.asReadonly();
  readonly bargeIn = this.bargeInOn.asReadonly();
  readonly talkMode = this.talkModeOn.asReadonly();

  setPauseMs(value: number): void {
    const pauseMs = clampPauseMs(value);
    this.pause.set(pauseMs);
    this.storage.write(PAUSE_KEY, `${pauseMs}`);
  }

  /** Takes the pause the server holds; null or absent keeps the one of this browser. */
  adopt(serverPauseMs: number | null | undefined): void {
    if (typeof serverPauseMs === 'number') {
      this.pause.set(clampPauseMs(serverPauseMs));
    }
  }

  async switchBargeIn(on: boolean): Promise<boolean> {
    const run = ++this.switchRun;
    const allowed = !on || (await this.access.probe(null)) === MICROPHONE_ALLOWED;
    if (run !== this.switchRun) {
      return this.bargeInOn();
    }
    this.bargeInOn.set(on && allowed);
    this.storage.write(BARGE_IN_KEY, bargeInValue(on && allowed));
    return on && allowed;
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
