// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Inside the notice of the AI section (kc-llm-unassigned-tasks), while no default model is chosen: one line per task that
 * has no model. With exactly one model that is ready, each line has a command that gives the task this model; with more the
 * owner chooses on the card "Model per task", with none the notice says so. A refusal is shown below; a choice refused for a
 * missing proof at the house shows the step and is sent once more after it.
 * @param tasks - The tasks without a model
 * @param savingTaskKey - The task whose choice is being saved; null when none
 * @param errorKey - i18n key of the last refusal; null when there is none
 * @param kept - The choice that waits for the owner's proof
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcKeptCall } from '../../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../../auth/step-up/kc-step-up-again.component';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmTask } from '../../shared/llm-task.interface';
import { usableTaskModels } from '../../shared/usable-task-models.helper';
import { LlmSettingsPageService } from '../llm-settings-page.service';

@Component({
  selector: 'kc-llm-unassigned-tasks',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcStepUpAgainComponent],
  templateUrl: './kc-llm-unassigned-tasks.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmUnassignedTasksComponent {
  private readonly page = inject(LlmSettingsPageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly translate = inject(TranslateService);

  readonly tasks = input.required<readonly LlmTask[]>();

  protected readonly savingTaskKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();

  protected readonly usable = computed(() => usableTaskModels(this.page.providers(), this.page.models(), this.page.allowKeyOverPlainHttp()));
  protected readonly only = computed<LlmModel | null>(() => (this.usable().length === 1 ? this.usable()[0] : null));

  protected use(task: LlmTask, model: LlmModel): void {
    this.kept.drop();
    this.errorKey.set(null);
    this.savingTaskKey.set(task.taskKey);
    this.page
      .setTaskModel(task.taskKey, model.modelId)
      .pipe(
        finalize(() => this.savingTaskKey.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((errorKey) => {
        if (errorKey !== AuthErrorKeys.FRESH_SIGN_IN) {
          this.errorKey.set(errorKey);
          return;
        }
        const label = String(this.translate.instant(task.labelKey));
        this.kept.keep(() => this.use(task, model), { key: 'auth.step-up.after.task-model', params: { task: label, name: model.modelName } });
      });
  }
}
