// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Mikrofon & Spracherkennung Test" of the section "Sprache" of the settings page: the choice of the microphone (the system default or one of the
 * listed microphones, kept in the browser; the names appear after the microphone was allowed once; a chosen microphone that is
 * not connected stays chosen, is shown as not connected and named in a hint, and the system default is used meanwhile), a check of four lines
 * (secure context, getUserMedia, a real microphone request, the speech recognition), and a recording of at most five
 * seconds with a level meter, playback and the text that the speech recognition returns for it. Commands are icons with a
 * tooltip, except the start of the check, which is a button in words because no icon says it;
 * the state and the result are in words, never in colour alone; a muted microphone is named below the recording instead of the
 * hint for a quiet one. The hint (a text of the app) says where the recording goes and
 * that it is not stored; the app's explanation extras (KC_EXPLANATION_EXTRAS), if any, follow it with the topic "microphone"; when the speech recognition is not set up, the card says that it is switched off
 * and that the card "Spracherkennung" next to it switches it on. The page logic is in the service the card provides, which also ends the
 * microphone, the timer and the playback with the card. When the app gives KC_MIC_PERMISSION_RESET (e.g. a desktop window that
 * remembers a refusal) and the microphone check failed because the microphone was refused, an icon command next to the check
 * resets the permission and runs the check again; without the port the card never offers it.
 * @param test - The page logic of the card
 * @param bars - The indexes of the bars of the level meter
 * @param recordingSeconds - The length limit of a recording, for the tooltip
 * @param extras - The app's explanation extras; null when the app gives none
 * @param missingOptionKeys - The texts of the picker entry of a chosen microphone that is not connected, with and without its name
 */
import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, OnInit } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { MicrophoneTestService } from './microphone-test.service';
import { MICROPHONE_CHECK_NAME_KEYS, MicrophoneDeviceKeys } from '../shared/microphone-test-keys.constants';
import { SPEECH_RECORDING_SECONDS, SpeechLimits } from '../shared/speech.constants';
import { KC_EXPLANATION_EXTRAS, KcExplanationExtrasInputs, KcIconCommandDirective } from '../../core';
import { DIAGNOSTIC_STATE_ICONS, SPEECH_MICROPHONE_TEST_ICONS } from './speech-microphone-test-icons.constants';

const MICROPHONE_EXTRAS_INPUTS: KcExplanationExtrasInputs = { topic: 'microphone', text: null, describedBy: null };

@Component({
  selector: 'kc-speech-microphone-test-card',
  imports: [NgComponentOutlet, TranslateModule, FaIconComponent, KcIconCommandDirective],
  providers: [MicrophoneTestService],
  templateUrl: './speech-microphone-test-card.component.html',
  styleUrl: './speech-microphone-test-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechMicrophoneTestCardComponent implements OnInit {
  /** Keeps the title for screen readers only, where the section above already shows the same words. */
  readonly headingHidden = input(false);

  protected readonly test = inject(MicrophoneTestService);

  protected readonly extras = inject(KC_EXPLANATION_EXTRAS, { optional: true });
  protected readonly extrasInputs: Record<string, unknown> = { ...MICROPHONE_EXTRAS_INPUTS };

  protected readonly icons = SPEECH_MICROPHONE_TEST_ICONS;
  protected readonly stateIcons = DIAGNOSTIC_STATE_ICONS;
  protected readonly checkNames = MICROPHONE_CHECK_NAME_KEYS;
  protected readonly bars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly barCount = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly recordingSeconds = { seconds: SPEECH_RECORDING_SECONDS };
  protected readonly missingOptionKeys = { named: MicrophoneDeviceKeys.MISSING_OPTION, unnamed: MicrophoneDeviceKeys.MISSING_OPTION_UNNAMED };

  ngOnInit(): void {
    this.test.start();
  }
}
