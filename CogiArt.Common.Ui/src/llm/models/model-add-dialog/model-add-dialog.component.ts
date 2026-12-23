// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to add an AI model. A model has two names: the exact name at the provider (it may contain a slash) and the id
 * in the app (unique, no slash, not only dots, because it becomes part of a web address). The id is proposed from the
 * name at the provider, with a slash replaced, until the owner types an id himself. The entries are checked before
 * they are sent; a refusal of the API is explained inside the dialog. While the save runs, the dialog cannot be closed
 * (cancel is off and the opener refuses a dismiss); when it is destroyed during the save, no confirmation follows. Esc closes it only while nothing is typed, and a click
 * on the backdrop never does. Open it with
 * KC_DIALOG_OPENER and the injector of the page, so it shares the page service.
 * @param providerChoice - The provider the owner chose; empty = the first provider
 * @param apiModelId - The text of the field "model at the provider"
 * @param modelName - The display name
 * @param typedModelId - The id the owner typed; ignored while the id was not touched
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { COMMON_SAVED_KEY, KC_NOTIFIER } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { modelFormErrorKey, suggestModelId } from '../../shared/model-form.helper';
import { kcReportUnsavedInput } from '../../../core/unsaved-input/kc-report-unsaved-input.helper';

@Component({
  selector: 'kc-llm-model-add-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcExplanationComponent],
  templateUrl: './model-add-dialog.component.html',
  styleUrl: './model-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'closeOnEscape()' },
})
export class KcLlmModelAddDialogComponent {
  private readonly page = inject(LlmSettingsPageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly idMaxLength = LlmLimits.MODEL_ID_MAX_LENGTH;
  readonly apiIdMaxLength = LlmLimits.API_MODEL_ID_MAX_LENGTH;
  readonly nameMaxLength = LlmLimits.MODEL_NAME_MAX_LENGTH;

  readonly providers = computed(() => this.page.providers().filter((provider) => !provider.isShared));
  readonly providerChoice = signal('');
  readonly apiModelId = signal('');
  readonly modelName = signal('');
  readonly typedModelId = signal<string | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);

  readonly providerId = computed(() => (this.providerChoice() !== '' ? this.providerChoice() : (this.providers()[0]?.providerId ?? '')));
  readonly modelId = computed(() => this.typedModelId() ?? suggestModelId(this.apiModelId()));

  constructor() {
    kcReportUnsavedInput({ input: () => this.dirty() });
  }

  closeOnEscape(): void {
    if (!this.busy() && !this.dirty()) this.activeModal.dismiss();
  }

  private dirty(): boolean {
    return this.apiModelId() !== '' || this.modelName() !== '' || this.typedModelId() !== null;
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const request = {
      modelId: this.modelId().trim(),
      modelName: this.modelName().trim(),
      apiModelId: this.apiModelId().trim(),
      providerId: this.providerId(),
    };
    const clientKey = modelFormErrorKey(request);
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .addModel(request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((key) => {
        this.busy.set(false);
        this.finish(key);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(errorKey: string | null): void {
    if (errorKey === null) {
      this.notifier.success?.(COMMON_SAVED_KEY);
      this.activeModal.close(true);
      return;
    }
    this.errorKey.set(errorKey);
  }
}
