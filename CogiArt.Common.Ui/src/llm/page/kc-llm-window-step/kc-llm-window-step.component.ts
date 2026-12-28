// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One step of the provider or model card on its own, in the small window of the server's address: it opens the same dialog the
 * card opens, with the same proof, and says how it ended. After a saved key the provider's models are fetched and their result is
 * shown, as on the card.
 * @param kind - The step
 * @param reference - The provider the step is about; unused for a new entry
 * @param stepEnded - True when the change was made, false when it was given up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, Injector, input, OnInit, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KC_LARGE_DIALOG, KcConfirmDialogComponent } from '../../../core/dialog';
import { KcLlmModelAddDialogComponent } from '../../models/model-add-dialog/model-add-dialog.component';
import { KcLlmModelSyncResultDialogComponent } from '../../models/model-sync-result-dialog/model-sync-result-dialog.component';
import { KcLlmProviderAddDialogComponent } from '../../providers/provider-add-dialog/provider-add-dialog.component';
import { ProviderDialogClose } from '../../providers/provider-dialog-close.interface';
import { KcLlmProviderEditDialogComponent } from '../../providers/provider-edit-dialog/provider-edit-dialog.component';
import { LLM_DIALOG_KEEPS_INPUT, LlmDialogTitles, LlmProviderDeleteTexts } from '../../shared/llm-dialog.constants';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { KcLlmWindowSteps } from '../../shared/llm-window-step.constants';
import { KcLlmWindowStepKind } from '../../shared/llm-window-step.type';
import { LlmSettingsPageService } from '../llm-settings-page.service';

const UNKNOWN_KEY = 'errors.generic';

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

  protected readonly page = inject(LlmSettingsPageService);
  protected readonly errorKey = signal<string | null>(null);
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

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
    this.page.load();
    this.page.loadAdministration();
  }

  private start(): void {
    if (this.kind() === KcLlmWindowSteps.PROVIDER_ADD) return this.addProvider();
    if (this.kind() === KcLlmWindowSteps.MODEL_ADD) return this.addModel();
    const provider = this.page.providers().find((entry) => entry.providerId === this.reference());
    if (provider === undefined || provider.isShared) {
      this.errorKey.set(UNKNOWN_KEY);
      return;
    }
    if (this.kind() === KcLlmWindowSteps.PROVIDER_EDIT) this.editProvider(provider);
    else this.deleteProvider(provider);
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

  private addModel(): void {
    const dialog = this.dialogs.open(KcLlmModelAddDialogComponent, { injector: this.injector, titleId: LlmDialogTitles.MODEL_ADD, ...LLM_DIALOG_KEEPS_INPUT });
    dialog.result.then(() => this.stepEnded.emit(true), () => this.stepEnded.emit(false));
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
    this.page
      .syncProviderModels(providerId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => {
        if (outcome.result === null) {
          this.errorKey.set(outcome.errorKey ?? UNKNOWN_KEY);
          return;
        }
        const result = outcome.result;
        const dialog = this.dialogs.open(KcLlmModelSyncResultDialogComponent, {
          injector: this.injector,
          titleId: LlmDialogTitles.MODEL_SYNC,
          size: KC_LARGE_DIALOG,
          configure: (shown) => shown.configure(result),
        });
        const done = (): void => this.stepEnded.emit(true);
        dialog.result.then(done, done);
      });
  }

  private deleteProvider(provider: LlmProvider): void {
    if (this.page.proofPerChange()) {
      this.page.deleteProvider(provider.providerId, provider.providerName).subscribe((key) => {
        if (key === null) this.stepEnded.emit(true);
        else if (key === AuthErrorKeys.FRESH_SIGN_IN) this.stepEnded.emit(false);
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
