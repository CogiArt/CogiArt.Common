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
import { CLOUD_RECOGNITION_MODELS, SpeechEngine, SpeechMissingModelState } from '../shared/speech.constants';
import { KC_SPEECH_AGREE_STEP, KC_SPEECH_INSTALL_STEP, kcSpeechStepRequest } from '../shared/speech-window-step.helper';
import { WriteResult } from '../../core';
import { megabytes, missingModelNameKey } from '../shared/speech-missing-model.helper';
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
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    let started = false;
    effect(() => {
      const stored = this.page.settings();
      if (stored === null || started) return;
      started = true;
      untracked(() => this.start(stored.engine));
    });
  }

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.windowStep.release());
    this.page.load();
  }

  private start(engine: UpdateSpeechSettingsRequest['engine']): void {
    const reference = this.reference();
    if (reference === KC_SPEECH_INSTALL_STEP) return this.install();
    if (reference.startsWith(KC_SPEECH_AGREE_STEP)) return this.agree(reference.slice(KC_SPEECH_AGREE_STEP.length));
    const change = kcSpeechStepRequest(reference, engine);
    if (change === null) return this.errorKey.set(UNKNOWN_KEY);
    const host = this.page.settings()?.cloudModelHosts?.find((entry) => entry.model === change.recognitionModel)?.host;
    const request = host === undefined ? change : { ...change, recognitionHost: host };
    const { key, value } = this.described(request);
    this.proven({ text: key, button: STEP_APPLY_KEY, target: value, host }, 'PUT', () => this.page.save(request));
  }

  // The agreement to a cloud service is given in the window of the proof itself; the service and where it goes come from the server.
  private agree(kind: string): void {
    const question = this.page.settings()?.cloudQuestions?.find((entry) => entry.kind === kind);
    if (question === undefined) return this.errorKey.set(UNKNOWN_KEY);
    this.proven({ text: 'settings.speech.step-agree', button: STEP_APPLY_KEY, target: question.service, host: question.host }, 'POST', () => this.page.agree(question));
  }

  // A download is named with its size before the proof.
  private install(): void {
    const missing = this.page.status()?.missingModels?.filter((model) => model.state !== SpeechMissingModelState.INSTALLING) ?? [];
    if (missing.length === 0) return this.errorKey.set(UNKNOWN_KEY);
    const names = missing.map((model) => this.translate.instant(missingModelNameKey(model.id)) as string).join(', ');
    const size = megabytes(missing.reduce((sum, model) => sum + model.sizeBytes, 0));
    this.proven({ text: 'settings.speech.step-install', button: STEP_APPLY_KEY, target: `${names} (${size} MB)` }, 'POST', () =>
      this.page.installModels(missing.map((model) => model.id)),
    );
  }

  private described(request: UpdateSpeechSettingsRequest): { key: string; value: string } {
    const of = (key: string, value = ''): { key: string; value: string } => ({ key, value });
    if (request.pauseMs !== undefined) return of('settings.speech.step-pause', String(request.pauseMs));
    if (request.aiCorrection !== undefined) return of(request.aiCorrection ? 'settings.speech.step-correction-on' : 'settings.speech.step-correction-off');
    if (request.cleanup !== undefined) return of(request.cleanup ? 'settings.speech.step-cleanup-on' : 'settings.speech.step-cleanup-off');
    if (request.recognitionModel !== undefined) {
      const cloud = CLOUD_RECOGNITION_MODELS.find((model) => model.id === request.recognitionModel);
      const name = cloud === undefined ? request.recognitionModel : `${cloud.name} – ${request.recognitionHost ?? ''}`;
      return of('settings.speech.step-model', name);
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
