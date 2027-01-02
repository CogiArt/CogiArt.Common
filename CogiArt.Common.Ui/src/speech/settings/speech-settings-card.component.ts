// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Spracherkennung" of the section "Sprache" of the settings page: the engine (none, or on with the service Klacks.Stt),
 * the recognition model (two of the local service, left out when the server says the app runs without one (localModelsAvailable false), and one of each cloud provider; a cloud one can be chosen only when its provider has a key, and a warning says as long as it is chosen that the recording leaves the house), the slider of the speech pause and the state of the service with an icon command to ask again. There is
 * no address, no key and no save button: the app knows where Klacks.Stt runs (its configuration hands it the address), and every
 * change is saved at once. The engine is saved as soon as it is chosen (the model the same way; until a newly chosen one is loaded a hint says that Parakeet stands in), one save at a time (the select is busy and disabled while it
 * runs); a refusal puts the select back and shows its text, a success shows the app's confirmation (KC_NOTIFIER success, if the app
 * offers one) and reloads the settings and the state. Where the app only holds the settings (settingsOnly) there is no voice card, so
 * the voice of the spoken replies is chosen here and saved the same way. The
 * slider of the speech pause (the silence that ends a recording of the assistant microphone) is saved when the slider is let go,
 * never per step: at the server first and in this browser only when the server took it (a refusal puts the slider back); without
 * settings to save to (not loaded, or managed) it is stored in this browser at once. While the settings come from a linked app (managed) every control is read-only
 * and a note says so. A cloud service of those settings this app did not send to before is named with a button to agree; until then the app keeps its own choice; when that app recognises speech locally and this device has no local service, the card says that speech input is off. When Klacks.Stt does not answer, the state says in words
 * that the speech recognition is not running and how the app starts it (speech.status.unreachable, a text of the app). Models the
 * speech service does not have are listed with size, source and licence and one button that asks to download exactly those; while
 * they load the row says so, a failed one names why, and the button stays for another attempt. The switch of the AI
 * correction (the default model mends obvious mishearings after the recognition; on by default) is saved at once like the engine,
 * sharing its busy state; a refusal puts the switch back. The switch of the local smoothing of German dictation (off by default) is
 * saved the same way; it is disabled with a note while no local cleanup service is configured (a switch left on stays
 * switchable off), says when the service does not answer
 * and shows a hint when recent smoothings were often too slow (the server never switches it off). When the app post-processes in one
 * merged call (postProcessMerged), the AI correction switch is named for smoothing and correcting, a note says plainly that without a
 * model chosen for the task "speech-postprocess" the text stays as recognised, and the local smoothing switch is left out. The card provides the page service,
 * so the data ends with it. A save the house wants proof for puts the control back, shows the step before a sensitive change and, once
 * confirmed, sends the same save again.
 * @param busy - A save of the engine is running
 * @param errorKey - i18n key of the refusal of the last save; null when there is none
 * @param pauseMs - The speech pause shown by the slider, in milliseconds
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, input, linkedSignal, OnInit, signal, untracked, ElementRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { EMPTY, finalize, Observable } from 'rxjs';
import { UpdateSpeechSettingsRequest } from '../shared/update-speech-settings-request.interface';
import { SpeechInputPreferencesService } from './speech-input-preferences.service';
import { SpeechSettingsPageService } from './speech-settings-page.service';
import { KcAfterProof } from '../../auth/step-up/kc-after-proof.interface';
import { KcKeptCall } from '../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { SpeechPause } from '../shared/speech-input.constants';
import { SpeechCloudQuestion } from '../shared/speech-cloud-question.interface';
import { COMMON_SAVED_KEY, WriteResult, KC_NOTIFIER, KcIconCommandDirective, KcLinkedSourceLinkComponent, kcOnLinkedRefresh } from '../../core';
import { KcExplanationComponent } from '../../core/explanation';
import {
  CLOUD_RECOGNITION_MODELS,
  RecognitionModel,
  SpeechCleanupServiceState,
  SpeechEngine,
  SpeechMissingModelState,
  SpeechReason,
} from '../shared/speech.constants';
import { missingModelFailureKey, missingModelNameKey, megabytes } from '../shared/speech-missing-model.helper';
import { recognitionModelHintKey } from '../shared/recognition-model-hint.helper';
import { clampPauseMs } from '../shared/speech-input-preferences.helper';
import { SpeechOutageService } from '../outage/speech-outage.service';
import { speechStatusTextKey } from '../shared/speech-status-text.helper';
import { SPEECH_SETTINGS_ICONS } from './speech-settings-icons.constants';
import { DEFAULT_REPLY_VOICE, SPEECH_VOICE_OPTIONS } from '../shared/speech-voices.constants';
import { kcLlmWindowAsker } from '../../llm/shared/llm-window-asker.helper';
import { KC_SPEECH_AGREE_STEP, KC_SPEECH_WINDOW_STEP, kcSpeechStepReference } from '../shared/speech-window-step.helper';

@Component({
  selector: 'kc-speech-settings-card',
  host: { 'data-kc-shown': 'conduct/settings-speech' },
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcLinkedSourceLinkComponent, KcStepUpAgainComponent],
  providers: [SpeechSettingsPageService],
  templateUrl: './speech-settings-card.component.html',
  styleUrl: './speech-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechSettingsCardComponent implements OnInit {
  protected readonly page = inject(SpeechSettingsPageService);
  private readonly preferences = inject(SpeechInputPreferencesService);
  /** Inside a frame what names a cloud service or a download is done on the own page; the rest is changed here. */
  readonly windowAt = input<string | null>(null);
  protected readonly framed = computed(() => this.windowAt() !== null);
  private readonly ask = kcLlmWindowAsker(inject<ElementRef<HTMLElement>>(ElementRef).nativeElement);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly kept = new KcKeptCall();
  protected readonly outage = inject(SpeechOutageService);

  protected readonly icons = SPEECH_SETTINGS_ICONS;
  protected readonly engines = SpeechEngine;
  protected readonly models = RecognitionModel;
  protected readonly cloudModels = CLOUD_RECOGNITION_MODELS;
  protected readonly voices = SPEECH_VOICE_OPTIONS;
  protected readonly defaultVoice = DEFAULT_REPLY_VOICE;
  protected readonly pauseLimits = SpeechPause;
  protected readonly cleanupStates = SpeechCleanupServiceState;
  protected readonly modelStates = SpeechMissingModelState;
  protected readonly nameKey = missingModelNameKey;
  protected readonly failureKey = missingModelFailureKey;
  protected readonly megabytes = megabytes;

  protected readonly missingModels = computed(() => this.page.status()?.missingModels ?? []);
  protected readonly installable = computed(() => this.missingModels().filter((model) => model.state !== SpeechMissingModelState.INSTALLING));
  protected readonly installableSize = computed(() => ({ size: megabytes(this.installable().reduce((sum, model) => sum + model.sizeBytes, 0)) }));

  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly pauseMs = linkedSignal(() => this.preferences.pauseMs());
  protected readonly pauseParams = computed(() => ({ ms: this.pauseMs() }));

  protected readonly statusTextKey = computed(() => this.page.statusErrorKey() ?? speechStatusTextKey(this.page.status()));
  protected readonly statusReady = computed(() => this.page.statusErrorKey() === null && this.page.status()?.ready === true);

  protected readonly modelHintKey = computed(() => {
    const stored = this.page.settings();
    return stored === null ? null : recognitionModelHintKey(stored.recognitionModel, this.page.status()?.chosenModel ?? null);
  });

  private readonly outageReasons = computed<readonly string[]>(() => {
    const status = this.page.status();
    if (this.page.settings()?.settingsOnly === true || this.page.statusErrorKey() !== null || status === null || status.ready) return [];
    if (status.reason !== SpeechReason.UNREACHABLE && status.reason !== SpeechReason.REFUSED) return [];
    return [speechStatusTextKey(status), this.modelHintKey()].filter((key): key is string => key !== null);
  });
  protected readonly toldAbove = computed(() => this.outage.shown() && this.outageReasons().length > 0);

  protected readonly cloudChosen = computed(() => CLOUD_RECOGNITION_MODELS.some((model) => model.id === this.page.settings()?.recognitionModel));

  protected readonly cloudMustBeChosen = computed(() => {
    const stored = this.page.settings();
    return stored !== null && stored.managed !== true && stored.localModelsAvailable === false && stored.engine === SpeechEngine.NONE && (stored.cloudQuestions?.length ?? 0) === 0;
  });
  protected readonly usableCloudModels = computed(() =>
    CLOUD_RECOGNITION_MODELS.filter((model) => this.page.settings()?.usableCloudModels.includes(model.id)),
  );

  protected readonly cloudHosts = computed(
    () => new Map<string, string>(this.page.settings()?.cloudModelHosts?.map((entry) => [entry.model, entry.host]) ?? []),
  );

  constructor() {
    effect(() => this.preferences.adopt(this.page.settings()?.pauseMs));
    effect(() => {
      const reasons = this.outageReasons();
      untracked(() => this.outage.report('input', reasons));
    });
    this.destroyRef.onDestroy(() => this.outage.report('input', []));
    kcOnLinkedRefresh(() => this.page.reload());
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected onEngine(select: HTMLSelectElement): void {
    const stored = this.page.settings();
    const engine = Object.values(SpeechEngine).find((candidate) => candidate === select.value);
    if (stored === null || engine === undefined || this.busy() || engine === stored.engine) {
      select.value = stored?.engine ?? SpeechEngine.LOCAL_STT;
      return;
    }
    this.save({ engine }, this.afterChoice(select, engine), () => (select.value = stored.engine), undefined, true);
  }

  protected onModel(select: HTMLSelectElement): void {
    const stored = this.page.settings();
    const recognitionModel = Object.values(RecognitionModel).find((candidate) => candidate === select.value);
    if (stored === null || recognitionModel === undefined || this.busy() || recognitionModel === stored.recognitionModel) {
      select.value = stored?.recognitionModel ?? RecognitionModel.PARAKEET;
      return;
    }
    this.save(this.choice(stored.engine, recognitionModel), this.afterChoice(select, recognitionModel), () => (select.value = stored.recognitionModel));
  }

  protected onVoice(select: HTMLSelectElement): void {
    const stored = this.page.settings();
    const current = stored?.replyVoice ?? DEFAULT_REPLY_VOICE;
    const voice = this.voices.find((candidate) => candidate.id === select.value);
    if (stored === null || voice === undefined || this.busy() || voice.id === current) {
      select.value = current;
      return;
    }
    this.save({ engine: stored.engine, replyVoice: voice.id }, { key: 'auth.step-up.after.voice' }, () => (select.value = current));
  }

  protected onAiCorrection(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.aiCorrection ?? input.checked;
      return;
    }
    const after = { key: input.checked ? 'auth.step-up.after.correction-on' : 'auth.step-up.after.correction-off' };
    this.save({ engine: stored.engine, aiCorrection: input.checked }, after, () => (input.checked = stored.aiCorrection));
  }

  protected onCleanup(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || (stored.cleanupService === SpeechCleanupServiceState.NOT_CONFIGURED && !stored.cleanup)) {
      input.checked = stored?.cleanup ?? input.checked;
      return;
    }
    const after = { key: input.checked ? 'auth.step-up.after.cleanup-on' : 'auth.step-up.after.cleanup-off' };
    this.save({ engine: stored.engine, cleanup: input.checked }, after, () => (input.checked = stored.cleanup));
  }

  protected onInstallModels(): void {
    const ids = this.installable().map((model) => model.id);
    if (this.busy() || ids.length === 0) return;
    this.write(() => this.page.installModels(ids), { key: 'auth.step-up.after.install-models' }, () => undefined, undefined, false);
  }

  protected previewPause(value: string): void {
    this.pauseMs.set(clampPauseMs(Number(value)));
  }

  protected savePause(value: string): void {
    const pauseMs = clampPauseMs(Number(value));
    const stored = this.page.settings();
    if (stored === null || stored.managed === true) {
      this.preferences.setPauseMs(pauseMs);
      return;
    }
    this.save(
      { engine: stored.engine, pauseMs },
      { key: 'auth.step-up.after.pause' },
      () => this.pauseMs.set(this.preferences.pauseMs()),
      () => this.preferences.setPauseMs(pauseMs),
    );
  }

  protected onAgree(question: SpeechCloudQuestion): void {
    const at = this.windowAt();
    if (at !== null) return this.openWindow(at, KC_SPEECH_AGREE_STEP + question.kind);
    if (!this.busy()) {
      const after = { key: 'auth.step-up.after.agree', params: { name: question.service } };
      this.write(() => this.page.agree(question), after, () => undefined);
    }
  }

  protected onWithdraw(question: SpeechCloudQuestion): void {
    if (!this.busy()) {
      const after = { key: 'auth.step-up.after.withdraw', params: { name: question.service } };
      this.write(() => this.page.withdraw(question), after, () => undefined);
    }
  }

  protected onUseCloud(recognitionModel: (typeof CLOUD_RECOGNITION_MODELS)[number]['id']): void {
    if (!this.busy()) {
      const name = CLOUD_RECOGNITION_MODELS.find((model) => model.id === recognitionModel)?.name ?? recognitionModel;
      this.save(this.choice(SpeechEngine.LOCAL_STT, recognitionModel), { key: 'auth.step-up.after.recognition', params: { name } }, () => undefined, undefined, true);
    }
  }

  private choice(engine: UpdateSpeechSettingsRequest['engine'], recognitionModel: NonNullable<UpdateSpeechSettingsRequest['recognitionModel']>): UpdateSpeechSettingsRequest {
    const recognitionHost = this.cloudHosts().get(recognitionModel);
    return recognitionHost === undefined ? { engine, recognitionModel } : { engine, recognitionModel, recognitionHost };
  }

  private afterChoice(select: HTMLSelectElement, value: string): KcAfterProof {
    const option = Array.from(select.options).find((candidate) => candidate.value === value);
    return { key: 'auth.step-up.after.recognition', params: { name: option?.textContent?.trim() ?? value } };
  }

  private save(request: UpdateSpeechSettingsRequest, after: KcAfterProof, revert: () => void, keep?: () => void, choosesEngine = false): void {
    let step = kcSpeechStepReference(request);
    const send = (current: UpdateSpeechSettingsRequest): Observable<WriteResult> => {
      step = kcSpeechStepReference(current);
      const at = this.windowAt();
      // Inside a frame a cloud service is only chosen in the protected window, with the agreement and the proof.
      if (at !== null && current.recognitionHost !== undefined) {
        revert();
        this.openWindow(at, step);
        return EMPTY;
      }
      return this.page.save(current);
    };
    this.write(() => (choosesEngine ? send(request) : this.page.withStoredEngine(request, send)), after, revert, keep, true, () => step);
  }

  private openWindow(at: string, reference: string): void {
    this.ask(at, KC_SPEECH_WINDOW_STEP, reference, () => this.page.reload());
  }

  private write(send: () => Observable<WriteResult>, after: KcAfterProof, revert: () => void, keep?: () => void, confirm = true, step?: () => string): void {
    this.kept.drop();
    this.busy.set(true);
    this.errorKey.set(null);
    send()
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
          // Refused inside the frame: the protected window takes the change at once; afterwards the card shows what the server holds.
          const at = this.windowAt();
          if (at !== null && step !== undefined && (result.errorKey === AuthErrorKeys.PROOF_NEEDED || result.errorKey === AuthErrorKeys.OWN_PAGE)) {
            this.errorKey.set(null);
            this.openWindow(at, step());
          } else if (result.errorKey === AuthErrorKeys.FRESH_SIGN_IN) {
            this.errorKey.set(null);
            this.kept.keep(() => this.write(send, after, revert, keep, confirm, step), after);
          }
          return;
        }
        keep?.();
        if (confirm) this.notifier.success?.(COMMON_SAVED_KEY);
      });
  }
}
