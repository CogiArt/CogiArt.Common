// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voice card of the app's speech settings: the switch that lets the app read its answers aloud (on by default), the choice of
 * the voice among the ten voices, the label "computer-generated voice", the state of the voice (ready, not set up, voice model not
 * installed, the service does not answer) with an icon command to ask again, and an icon command that plays a sample sentence (it
 * works with the switch off, as soon as the voice is ready). The switch and the voice are saved at once, one at a time; while the settings
 * come from a linked app the voice is read only and the switch stays usable, since it belongs to this app; inside a frame around
 * several apps the card then points to the shared settings and shows no link to the linked app. a refusal
 * puts the control back and shows its text, a success shows the app's confirmation (KC_NOTIFIER success, if the app offers it).
 * The text of a sample goes only to the service of the recognition card, like every spoken text. The card provides the page
 * service. The switch for speech interruption (speaking over a spoken reply stops it and starts a recording; off by default) is a
 * preference of this browser, not of the server: it is stored at once, without a request or a toast. Switching it on asks for
 * the microphone once; refused or failed, the switch stays off and a text says why.
 * @param busy - A save is running
 * @param errorKey - i18n key of the refusal of the last save; null when there is none
 * @param bargeInDenied - Switching speech interruption on failed, because the microphone was not allowed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal, effect, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { COMMON_SAVED_KEY, KC_NOTIFIER, KcIconCommandDirective, KcLinkedSourceLinkComponent, kcOnLinkedRefresh } from '../../core';
import { KcExplanationComponent } from '../../core/explanation';
import { SpeechInputPreferencesService } from '../settings/speech-input-preferences.service';
import { DEFAULT_REPLY_VOICE, SAMPLE_TEXT_KEY, SPEECH_VOICE_OPTIONS } from '../shared/speech-voices.constants';
import { SpeechOutageService } from '../outage/speech-outage.service';
import { SpeechFailureKind } from '../shared/speech.constants';
import { voiceStatusTextKey } from '../shared/voice-status-text.helper';
import { VoiceSettingsUpdate } from '../shared/voice-settings-update.interface';
import { SPEECH_VOICE_ICONS } from './speech-voice-icons.constants';
import { SpeechVoicePageService } from './speech-voice-page.service';

const OUTAGE_REASONS: readonly string[] = [
  SpeechFailureKind.UNREACHABLE,
  SpeechFailureKind.REFUSED,
  SpeechFailureKind.BAD_ANSWER,
  SpeechFailureKind.MODELS_INSTALLING,
  SpeechFailureKind.MODELS_INSTALL_RETRYING,
  SpeechFailureKind.MODELS_INSTALL_NEEDS_ADMIN_KEY,
  SpeechFailureKind.MODELS_INSTALL_REFUSED,
  SpeechFailureKind.MODELS_NOT_INSTALLED,
];

@Component({
  selector: 'kc-speech-voice-card',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcLinkedSourceLinkComponent],
  providers: [SpeechVoicePageService],
  templateUrl: './speech-voice-card.component.html',
  styleUrl: './speech-voice-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechVoiceCardComponent {
  protected readonly page = inject(SpeechVoicePageService);
  protected readonly preferences = inject(SpeechInputPreferencesService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  protected readonly icons = SPEECH_VOICE_ICONS;
  protected readonly voices = SPEECH_VOICE_OPTIONS;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly bargeInDenied = signal(false);

  protected readonly selectedVoice = computed(() => this.page.settings()?.replyVoice ?? DEFAULT_REPLY_VOICE);
  protected readonly statusTextKey = computed(() => voiceStatusTextKey(this.page.voice()));
  protected readonly voiceReady = computed(() => this.page.voice()?.ready === true);
  private readonly outage = inject(SpeechOutageService);
  private readonly outageReasons = computed<readonly string[]>(() => {
    const voice = this.page.voice();
    return voice !== null && !voice.ready && voice.reason !== null && OUTAGE_REASONS.includes(voice.reason) ? [this.statusTextKey()] : [];
  });
  protected readonly toldAbove = computed(() => this.outage.shown() && this.outageReasons().length > 0);

  constructor() {
    effect(() => {
      const reasons = this.outageReasons();
      untracked(() => this.outage.report('output', reasons));
    });
    this.destroyRef.onDestroy(() => this.outage.report('output', []));
    kcOnLinkedRefresh(() => this.page.reloadQuietly());
  }

  protected onReplies(input: HTMLInputElement): void {
    const stored = this.page.settings()?.spokenReplies ?? true;
    this.save({ spokenReplies: input.checked }, () => (input.checked = stored));
  }

  protected onVoice(select: HTMLSelectElement): void {
    const stored = this.selectedVoice();
    const chosen = this.voices.find((voice) => voice.id === select.value);
    if (chosen === undefined) {
      select.value = stored;
      return;
    }
    this.save({ replyVoice: chosen.id }, () => (select.value = stored));
  }

  protected async onBargeIn(input: HTMLInputElement): Promise<void> {
    const wanted = input.checked;
    this.bargeInDenied.set(false);
    const on = await this.preferences.switchBargeIn(wanted);
    input.checked = on;
    this.bargeInDenied.set(wanted && !on);
  }

  protected playSample(): void {
    if (!this.voiceReady()) return;
    this.page.playSample(this.translate.instant(SAMPLE_TEXT_KEY));
  }

  protected stopSample(): void {
    this.page.stopSample();
  }

  private save(update: VoiceSettingsUpdate, revert: () => void): void {
    if (this.busy() || this.page.settings() === null) {
      revert();
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .saveVoice(update)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.handledByApp === true) {
          revert();
          return;
        }
        this.errorKey.set(result.errorKey);
        if (result.errorKey !== null) {
          revert();
          return;
        }
        this.notifier.success?.(COMMON_SAVED_KEY);
      });
  }
}
