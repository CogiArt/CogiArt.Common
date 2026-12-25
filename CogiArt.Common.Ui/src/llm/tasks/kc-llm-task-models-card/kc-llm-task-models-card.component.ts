// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modell pro Aufgabe" of the AI settings (kc-llm-task-models-card; it injects the LlmSettingsPageService of its page): one
 * row per task the app declared, each with a select whose first option is the default model ("Standardmodell (<name>)", sent as
 * null) followed by the enabled models of the providers that can answer (switched on, key stored when one is needed, address
 * allowed by the API's rule with the app's switch for a key over plain http). A model whose
 * API id looks like a reasoning model carries "slow" in its option text, a task that waits on the answer says that a fast model is
 * recommended, and a stored model that no longer answers is named as switched off while the select shows the default; all three are
 * hints, never a block. A task that does not fall back to the default model (fallbackToDefault false; always the speech correction and
 * the speech post-processing) offers "No correction" (speech correction), "No post-processing" (speech post-processing: the text then
 * stays as recognised, no smoothing and no correction) or "No model" in place of the default; only while no usable model of its own answers
 * (effectiveModelId null) does it say that it does not run without a model. When the API names a provider whose stored key it can no
 * longer read as the cause (keyUnreadableProviderId), the row says so instead, with the provider's name: that the default model
 * answers (effective model set) or that the task runs without a model; the stored model is then not called switched off. A choice is saved at once; a refusal is shown below its row and the select returns to the stored choice;
 * so it does, without a text, when the app handles the error itself (the write then completes without an answer).
 * A choice refused for a missing proof at the house also shows the step below its row; after it the same choice is sent once
 * more, Cancel drops it.
 * Without declared tasks the card renders nothing.
 * @param savingTaskKey - The task whose choice is being saved; null when none
 * @param errors - i18n key of the last refusal per task key
 * @param kept - The choice that waits for the owner's proof
 * @param keptTaskKey - The task whose row shows the step
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { KcExplanationComponent } from '../../../core/explanation';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { providerCanAnswer } from '../../shared/default-model-readiness.helper';
import { isSlowModel } from '../../shared/is-slow-model.helper';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmTask } from '../../shared/llm-task.interface';
import { TaskModelOption } from './task-model-option.interface';
import { TaskKeyUnreadableHint } from './task-key-unreadable-hint.interface';
import { TaskNoModelTexts } from './task-no-model-texts.interface';
import { KcAfterProof } from '../../../auth/step-up/kc-after-proof.interface';
import { KcKeptCall } from '../../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';

const DEFAULT_VALUE = '';
const SPEECH_TASK_NO_MODEL_TEXTS: Readonly<Record<string, TaskNoModelTexts>> = {
  'speech-correction': { option: 'ai-settings.task.no-correction-option', hint: 'ai-settings.task.no-correction-hint' },
  'speech-postprocess': { option: 'ai-settings.task.no-postprocess-option', hint: 'ai-settings.task.no-postprocess-hint' },
};
const NO_MODEL_TEXTS: TaskNoModelTexts = { option: 'ai-settings.task.no-model-option', hint: 'ai-settings.task.no-model-hint' };
const KEY_UNREADABLE_FALLBACK_KEY = 'ai-settings.task.key-unreadable-fallback';
const KEY_UNREADABLE_NO_MODEL_KEY = 'ai-settings.task.key-unreadable-no-model';

@Component({
  selector: 'kc-llm-task-models-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcExplanationComponent, KcStepUpAgainComponent],
  templateUrl: './kc-llm-task-models-card.component.html',
  styleUrl: './kc-llm-task-models-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmTaskModelsCardComponent {
  protected readonly page = inject(LlmSettingsPageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly translate = inject(TranslateService);

  protected readonly defaultValue = DEFAULT_VALUE;
  protected readonly savingTaskKey = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly kept = new KcKeptCall();
  protected readonly keptTaskKey = signal<string | null>(null);

  protected readonly defaultModelName = computed(() =>
    this.page.defaultModelProblem() === null ? (this.page.models().find((model) => model.isDefault)?.modelName ?? null) : null,
  );

  protected readonly options = computed<readonly TaskModelOption[]>(() => {
    const usableProviders = new Map(
      this.page
        .providers()
        .filter((provider) => providerCanAnswer(provider, this.page.allowKeyOverPlainHttp()))
        .map((provider) => [provider.providerId, provider.providerName]),
    );
    return this.page
      .models()
      .filter((model) => model.isEnabled && usableProviders.has(model.providerId))
      .map((model) => ({
        modelId: model.modelId,
        modelName: model.modelName,
        providerName: usableProviders.get(model.providerId) ?? model.providerId,
        slow: isSlowModel(model.apiModelId),
      }));
  });

  protected noModelTexts(task: LlmTask): TaskNoModelTexts | null {
    if (task.fallbackToDefault !== false) return null;
    return SPEECH_TASK_NO_MODEL_TEXTS[task.taskKey] ?? NO_MODEL_TEXTS;
  }

  protected noModelHint(task: LlmTask): string | null {
    return task.effectiveModelId === null ? (this.noModelTexts(task)?.hint ?? null) : null;
  }

  protected keyUnreadableHint(task: LlmTask): TaskKeyUnreadableHint | null {
    const providerId = task.keyUnreadableProviderId ?? null;
    if (providerId === null) return null;
    const provider = this.page.providers().find((candidate) => candidate.providerId === providerId)?.providerName ?? providerId;
    return { key: task.effectiveModelId === null ? KEY_UNREADABLE_NO_MODEL_KEY : KEY_UNREADABLE_FALLBACK_KEY, params: { provider } };
  }

  protected selectedValue(task: LlmTask): string {
    return task.modelId !== null && task.modelId === task.effectiveModelId ? task.modelId : DEFAULT_VALUE;
  }

  protected disabledModelName(task: LlmTask): string | null {
    if (task.modelId === null || task.modelId === task.effectiveModelId) return null;
    const stored = this.page.models().find((model: LlmModel) => model.modelId === task.modelId);
    if (stored !== undefined && stored.providerId === (task.keyUnreadableProviderId ?? null)) return null;
    return stored?.modelName ?? task.modelId;
  }

  protected choose(task: LlmTask, select: HTMLSelectElement): void {
    this.kept.drop();
    this.send(task, select, select.value === DEFAULT_VALUE ? null : select.value);
  }

  // The select shows the stored choice again while the proof is asked; the same choice is sent once more after it.
  private send(task: LlmTask, select: HTMLSelectElement, modelId: string | null): void {
    const previous = this.selectedValue(task);
    let answered = false;
    this.savingTaskKey.set(task.taskKey);
    this.setError(task.taskKey, null);
    this.page
      .setTaskModel(task.taskKey, modelId)
      .pipe(
        finalize(() => this.savingTaskKey.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (errorKey) => {
          answered = true;
          if (errorKey === null) return;
          select.value = previous;
          if (errorKey !== AuthErrorKeys.FRESH_SIGN_IN) {
            this.setError(task.taskKey, errorKey);
            return;
          }
          this.keptTaskKey.set(task.taskKey);
          this.kept.keep(() => this.send(task, select, modelId), this.afterChoice(task, modelId));
        },
        complete: () => {
          if (!answered) select.value = previous;
        },
      });
  }

  private afterChoice(task: LlmTask, modelId: string | null): KcAfterProof {
    const label = String(this.translate.instant(task.labelKey));
    if (modelId === null) return { key: 'auth.step-up.after.task-default', params: { task: label } };
    const name = this.page.models().find((model) => model.modelId === modelId)?.modelName ?? modelId;
    return { key: 'auth.step-up.after.task-model', params: { task: label, name } };
  }

  private setError(taskKey: string, errorKey: string | null): void {
    this.errors.update((current) => {
      const next = { ...current };
      if (errorKey === null) delete next[taskKey];
      else next[taskKey] = errorKey;
      return next;
    });
  }
}
