// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One speech setting on its own, in the protected window: it is sent with the window step held, so it is made only with the own proof,
 * whose dialog names it (the cloud service and its host among it); opening the window alone changes nothing.
 * @param reference - The change, as kcSpeechStepReference wrote it
 * @param stepEnded - True when the change was made, false when it was given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, input, OnInit, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { KcOwnProofAction } from '../../auth/own-proof/kc-own-proof-action.interface';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { CLOUD_RECOGNITION_MODELS, SpeechEngine } from '../shared/speech.constants';
import { KC_SPEECH_AGREE_STEP, kcSpeechStepRequest } from '../shared/speech-window-step.helper';
import { WriteResult } from '../../core';
import { DataLlmSettingsService } from '../../llm/shared/data-llm-settings.service';
import { SPEECH_VOICE_OPTIONS } from '../shared/speech-voices.constants';
import { UpdateSpeechSettingsRequest } from '../shared/update-speech-settings-request.interface';
import { SpeechSettingsPageService } from './speech-settings-page.service';

const UNKNOWN_KEY = 'errors.generic';
const STEP_APPLY_KEY = 'settings.speech.step-apply';

@Component({
  selector: 'kc-speech-window-step',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule],
  providers: [SpeechSettingsPageService],
  template: `
    <div role="alert">
      @if (errorKey() ?? page.settingsErrorKey(); as key) {
        <p class="alert alert-danger">{{ key | translate }}</p>
        <button type="button" class="btn btn-secondary" (click)="stepEnded.emit(false)">{{ 'common.close' | translate }}</button>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSpeechWindowStepComponent implements OnInit {
  readonly reference = input.required<string>();
  readonly stepEnded = output<boolean>();

  protected readonly page = inject(SpeechSettingsPageService);
  protected readonly errorKey = signal<string | null>(null);
  private readonly translate = inject(TranslateService);
  private readonly windowStep = inject(KcWindowStep);
  private readonly llm = inject(DataLlmSettingsService);
  /** Only where every change takes a proof of its own does this window change anything. */
  private readonly proofPerChange = signal<boolean | null>(null);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    let started = false;
    effect(() => {
      const stored = this.page.settings();
      const proofPerChange = this.proofPerChange();
      if (stored === null || proofPerChange === null || started) return;
      started = true;
      untracked(() => (proofPerChange ? this.start(stored.engine) : this.errorKey.set(UNKNOWN_KEY)));
    });
  }

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.windowStep.release());
    this.page.load();
    this.llm
      .administration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (administration) => this.proofPerChange.set(administration.proofPerChange === true), error: () => this.proofPerChange.set(false) });
  }

  private start(engine: UpdateSpeechSettingsRequest['engine']): void {
    const reference = this.reference();
    if (reference.startsWith(KC_SPEECH_AGREE_STEP)) return this.agree(reference.slice(KC_SPEECH_AGREE_STEP.length));
    const change = kcSpeechStepRequest(reference, engine);
    if (change === null) return this.errorKey.set(UNKNOWN_KEY);
    const host = this.page.settings()?.cloudModelHosts?.find((entry) => entry.model === change.recognitionModel)?.host;
    const request = host === undefined ? change : { ...change, recognitionHost: host };
    const model = this.sentTo(request);
    const named = this.page.settings()?.cloudModelHosts ?? this.page.settings()?.cloudModelRecipients;
    const recipient = named?.find((entry) => entry.model === model)?.host;
    const { key, value } = this.described(request, model, recipient);
    this.proven({ text: key, button: STEP_APPLY_KEY, target: value, host: recipient }, 'PUT', () => this.page.save(request));
  }

  // The agreement to a cloud service is given in the window of the proof itself; the service and where it goes come from the server.
  private agree(kind: string): void {
    const question = this.page.settings()?.cloudQuestions?.find((entry) => entry.kind === kind);
    if (question === undefined) return this.errorKey.set(UNKNOWN_KEY);
    this.proven({ text: 'settings.speech.step-agree', button: STEP_APPLY_KEY, target: question.service, host: question.host }, 'POST', () => this.page.agree(question));
  }

  // The model recordings go to after the change: the chosen one, or the stored one when speech is switched on with it.
  private sentTo(request: UpdateSpeechSettingsRequest): string | undefined {
    if (request.recognitionModel !== undefined) return request.recognitionModel;
    const switches = request.pauseMs === undefined && request.aiCorrection === undefined && request.cleanup === undefined && request.replyVoice === undefined;
    const stored = this.page.settings()?.recognitionModel;
    return switches && request.engine !== SpeechEngine.NONE && CLOUD_RECOGNITION_MODELS.some((model) => model.id === stored) ? stored : undefined;
  }

  private described(request: UpdateSpeechSettingsRequest, model: string | undefined, recipient: string | undefined): { key: string; value: string } {
    const of = (key: string, value = ''): { key: string; value: string } => ({ key, value });
    if (request.pauseMs !== undefined) return of('settings.speech.step-pause', String(request.pauseMs));
    if (request.aiCorrection !== undefined) return of(request.aiCorrection ? 'settings.speech.step-correction-on' : 'settings.speech.step-correction-off');
    if (request.cleanup !== undefined) return of(request.cleanup ? 'settings.speech.step-cleanup-on' : 'settings.speech.step-cleanup-off');
    const voice = SPEECH_VOICE_OPTIONS.find((entry) => entry.id === request.replyVoice);
    if (voice !== undefined) return of('settings.speech.step-voice', this.translate.instant(voice.labelKey));
    if (model !== undefined) {
      const cloud = CLOUD_RECOGNITION_MODELS.find((entry) => entry.id === model);
      if (cloud === undefined) return of('settings.speech.step-model', model);
      if (recipient === undefined) return of('settings.speech.step-model-unnamed', cloud.name);
      return of('settings.speech.step-model', `${cloud.name} – ${recipient}`);
    }
    return of(request.engine === SpeechEngine.NONE ? 'settings.speech.step-engine-off' : 'settings.speech.step-engine-on');
  }

  /** Holds the window step while the change is sent: the server then asks for the proof, whose dialog names the change. */
  private proven(action: KcOwnProofAction, method: 'PUT' | 'POST', send: () => Observable<WriteResult>): void {
    this.windowStep.hold(action, method);
    send()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        this.windowStep.release();
        if (result.sessionEnded) return;
        // A given-up proof is a cancel, not an error to read.
        if (result.errorKey === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
        else if (result.errorKey !== null) this.errorKey.set(result.errorKey);
        else this.stepEnded.emit(true);
      });
  }
}
