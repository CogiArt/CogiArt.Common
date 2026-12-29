// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One step of the provider or model card on its own, in the small window of the server's address: it opens the same dialog the
 * card opens, with the same proof, and says how it ended. After a saved key the provider's models are fetched and their result is
 * shown, as on the card. A change of a model that the frame was refused is sent with the window step held, so it is made only
 * with the own proof, whose dialog names it: nothing changes by opening the window alone.
 * @param kind - The step
 * @param reference - The provider the step is about; unused for a new entry
 * @param stepEnded - True when the change was made, false when it was given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, Injector, input, OnInit, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { ModelSyncResult } from '../../shared/model-sync-result.interface';
import { TranslateModule } from '@ngx-translate/core';
import { KC_OWN_PROOF_ACTIONS } from '../../../auth/own-proof/kc-own-proof-actions.constants';
import { KcWindowStep } from '../../../auth/own-proof/kc-window-step.service';
import { KcLlmModelAddDialogComponent } from '../../models/model-add-dialog/model-add-dialog.component';
import { LlmRoutes } from '../../shared/llm-routes.constants';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KC_LARGE_DIALOG, KcConfirmDialogComponent } from '../../../core/dialog';
import { KcLlmModelSyncResultDialogComponent } from '../../models/model-sync-result-dialog/model-sync-result-dialog.component';
import { KcLlmProviderAddDialogComponent } from '../../providers/provider-add-dialog/provider-add-dialog.component';
import { ProviderDialogClose } from '../../providers/provider-dialog-close.interface';
import { KcLlmProviderEditDialogComponent } from '../../providers/provider-edit-dialog/provider-edit-dialog.component';
import { LLM_DIALOG_KEEPS_INPUT, LlmDialogTitles, LlmProviderDeleteTexts } from '../../shared/llm-dialog.constants';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { KC_LLM_SWITCH_OFF, KC_LLM_SWITCH_ON, KcLlmWindowSteps } from '../../shared/llm-window-step.constants';
import { LlmModel } from '../../shared/llm-model.interface';
import { KcLlmWindowStepKind } from '../../shared/llm-window-step.type';
import { LlmSettingsPageService } from '../llm-settings-page.service';

const UNKNOWN_KEY = 'errors.generic';
const STEP_APPLY_KEY = 'ai-settings.model.step-apply';

@Component({
  selector: 'kc-llm-window-step',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule],
  providers: [LlmSettingsPageService],
  template: `
    <div role="alert">
      @if (errorKey() ?? page.loadErrorKey(); as key) {
        <p class="alert alert-danger">{{ key | translate }}</p>
        <button type="button" class="btn btn-secondary" (click)="stepEnded.emit(false)">{{ 'common.close' | translate }}</button>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmWindowStepComponent implements OnInit {
  readonly kind = input.required<KcLlmWindowStepKind>();
  readonly reference = input.required<string>();
  readonly stepEnded = output<boolean>();
  /** Something was saved while the step goes on to show what came of it: closing that is done, not given up. */
  readonly saved = output<void>();

  protected readonly page = inject(LlmSettingsPageService);
  protected readonly errorKey = signal<string | null>(null);
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly windowStep = inject(KcWindowStep);

  constructor() {
    let seenLoading = false;
    let started = false;
    effect(() => {
      const loading = this.page.loading() || this.page.administrationLoading();
      seenLoading ||= loading;
      if (loading || !seenLoading || started || this.page.loadErrorKey() !== null) return;
      started = true;
      untracked(() => this.start());
    });
  }

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => this.windowStep.release());
    this.page.load();
    this.page.loadAdministration();
  }

  private start(): void {
    if (this.kind() === KcLlmWindowSteps.PROVIDER_ADD) return this.addProvider();
    if (this.kind() === KcLlmWindowSteps.MODEL_ADD) return this.addModel();
    if (this.kind() === KcLlmWindowSteps.MODEL_SYNC) return this.syncModels();
    if (this.kind() === KcLlmWindowSteps.MODEL_SWITCH) return this.switchModel();
    if (this.kind() === KcLlmWindowSteps.MODEL_DEFAULT) return this.chooseDefault();
    if (this.kind() === KcLlmWindowSteps.MODEL_DELETE) return this.deleteModel();
    const provider = this.page.providers().find((entry) => entry.providerId === this.reference());
    if (provider === undefined || provider.isShared) {
      this.errorKey.set(UNKNOWN_KEY);
      return;
    }
    if (this.kind() === KcLlmWindowSteps.PROVIDER_EDIT) {
      this.windowStep.hold(KC_OWN_PROOF_ACTIONS.providerUpdate, 'PUT');
      this.editProvider(provider);
    } else this.deleteProvider(provider);
  }

  private addModel(): void {
    this.windowStep.hold({ text: 'ai-settings.model.add-title', button: STEP_APPLY_KEY }, 'POST', LlmRoutes.MODELS);
    const dialog = this.dialogs.open(KcLlmModelAddDialogComponent, { injector: this.injector, titleId: LlmDialogTitles.MODEL_ADD, ...LLM_DIALOG_KEEPS_INPUT });
    dialog.result.then(() => this.stepEnded.emit(true), () => this.stepEnded.emit(false));
  }

  private switchModel(): void {
    const reference = this.reference();
    const on = reference.startsWith(KC_LLM_SWITCH_ON);
    const prefix = on ? KC_LLM_SWITCH_ON : KC_LLM_SWITCH_OFF;
    const model = reference.startsWith(prefix) ? this.modelOf(reference.slice(prefix.length)) : undefined;
    if (model === undefined) return this.errorKey.set(UNKNOWN_KEY);
    this.proven(on ? 'ai-settings.model.step-on' : 'ai-settings.model.step-off', model.modelName, 'PUT', () => this.finish(this.page.setModelEnabled(model.modelId, on)));
  }

  private chooseDefault(): void {
    const model = this.modelOf(this.reference());
    if (model === undefined) return this.errorKey.set(UNKNOWN_KEY);
    this.proven('ai-settings.model.step-default', model.modelName, 'PUT', () => this.finish(this.page.setDefaultModel(model.modelId)));
  }

  private deleteModel(): void {
    const model = this.modelOf(this.reference());
    // The proof dialog names the model itself; without a proof per change this window removes nothing.
    if (model === undefined || !this.page.proofPerChange()) return this.errorKey.set(UNKNOWN_KEY);
    this.finish(this.page.deleteModel(model.modelId));
  }

  private syncModels(): void {
    this.proven('ai-settings.model.step-sync', '', 'POST', () =>
      this.page
        .syncModels()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe((outcome) => {
          if (outcome.result === null) return this.ended(outcome.errorKey ?? UNKNOWN_KEY);
          this.showSyncResult(outcome.result);
        }),
    );
  }

  private modelOf(reference: string): LlmModel | undefined {
    return this.page.models().find((entry) => entry.id === reference);
  }

  /** Holds the window step while the change is sent: the server then asks for the proof, whose dialog names the change. */
  private proven(text: string, target: string, method: 'PUT' | 'POST', act: () => void): void {
    if (!this.page.proofPerChange()) return this.errorKey.set(UNKNOWN_KEY);
    this.windowStep.hold({ text, button: STEP_APPLY_KEY, target }, method);
    act();
  }

  private finish(call: Observable<string | null>): void {
    call.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((key) => this.ended(key));
  }

  // A given-up proof is a cancel, not an error to read.
  private ended(key: string | null): void {
    this.windowStep.release();
    if (key === null) this.stepEnded.emit(true);
    else if (key === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
    else this.errorKey.set(key);
  }

  private showSyncResult(result: ModelSyncResult): void {
    this.saved.emit();
    const dialog = this.dialogs.open(KcLlmModelSyncResultDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.MODEL_SYNC,
      size: KC_LARGE_DIALOG,
      configure: (shown) => shown.configure(result),
    });
    const done = (): void => this.stepEnded.emit(true);
    dialog.result.then(done, done);
  }

  private addProvider(): void {
    const dialog = this.dialogs.open(KcLlmProviderAddDialogComponent, { injector: this.injector, titleId: LlmDialogTitles.PROVIDER_ADD, ...LLM_DIALOG_KEEPS_INPUT });
    this.afterSave(dialog.result);
  }

  private editProvider(provider: LlmProvider): void {
    const dialog = this.dialogs.open(KcLlmProviderEditDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.PROVIDER_EDIT,
      ...LLM_DIALOG_KEEPS_INPUT,
      configure: (shown) => shown.configure(provider),
    });
    this.afterSave(dialog.result);
  }

  private afterSave(result: Promise<unknown>): void {
    result.then(
      (close: unknown) => this.fetchModels((close as ProviderDialogClose | null | undefined)?.keySavedFor ?? null),
      () => this.stepEnded.emit(false),
    );
  }

  private fetchModels(providerId: string | null): void {
    if (providerId === null) {
      this.stepEnded.emit(true);
      return;
    }
    this.saved.emit();
    this.page
      .syncProviderModels(providerId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => {
        if (outcome.result === null) {
          this.errorKey.set(outcome.errorKey ?? UNKNOWN_KEY);
          return;
        }
        this.showSyncResult(outcome.result);
      });
  }

  private deleteProvider(provider: LlmProvider): void {
    if (this.page.proofPerChange()) {
      this.page.deleteProvider(provider.providerId, provider.providerName).subscribe((key) => {
        if (key === null) this.stepEnded.emit(true);
        else if (key === AuthErrorKeys.PROOF_NEEDED) this.stepEnded.emit(false);
        else this.errorKey.set(key);
      });
      return;
    }
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({ ...LlmProviderDeleteTexts, messageParams: { name: provider.providerName } }),
    });
    dialog.result.then(
      () =>
        this.page.deleteProvider(provider.providerId).subscribe((key) => {
          if (key === null) this.stepEnded.emit(true);
          else this.errorKey.set(key);
        }),
      () => this.stepEnded.emit(false),
    );
  }
}
