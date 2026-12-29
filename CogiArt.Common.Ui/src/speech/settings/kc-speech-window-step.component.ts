// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One speech setting on its own, in the protected window: it names the change and makes it only after a yes, so opening the window
 * alone changes nothing. A cloud service the change would use is asked for with the proof, as at the card.
 * @param reference - The change, as kcSpeechStepReference wrote it
 * @param stepEnded - True when the change was made, false when it was given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, Injector, input, OnInit, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { CLOUD_RECOGNITION_MODELS, SpeechEngine } from '../shared/speech.constants';
import { kcSpeechStepRequest } from '../shared/speech-window-step.helper';
import { UpdateSpeechSettingsRequest } from '../shared/update-speech-settings-request.interface';
import { SpeechSettingsPageService } from './speech-settings-page.service';

const UNKNOWN_KEY = 'errors.generic';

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
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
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
    this.page.load();
  }

  private start(engine: UpdateSpeechSettingsRequest['engine']): void {
    const change = kcSpeechStepRequest(this.reference(), engine);
    if (change === null) {
      this.errorKey.set(UNKNOWN_KEY);
      return;
    }
    const host = this.page.settings()?.cloudModelHosts?.find((entry) => entry.model === change.recognitionModel)?.host;
    const request = host === undefined ? change : { ...change, recognitionHost: host };
    const { key, value } = this.described(request);
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({ titleKey: 'settings.speech.step-title', messageKey: key, messageParams: { value }, confirmKey: 'settings.speech.step-apply' }),
    });
    dialog.result.then(
      () => this.save(request),
      () => this.stepEnded.emit(false),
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

  private save(request: UpdateSpeechSettingsRequest): void {
    this.page
      .save(request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (result.sessionEnded) return;
        // A given-up proof is a cancel, not an error to read.
        if (result.errorKey === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
        else if (result.errorKey !== null) this.errorKey.set(result.errorKey);
        else this.stepEnded.emit(true);
      });
  }
}
