// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modelle" of the AI settings (kc-llm-models-card; it injects the LlmSettingsPageService of its page): the configured models with their provider, whether they are switched on and which one is
 * the default (a filled star; the star of any other model is the command "use as default"), and the commands add (the plus in
 * the header), update (the arrows in the header: asks every enabled provider for its models, one request that can take
 * minutes, and shows the answer in a dialog), switch on or off (the power icon of a row; the default model cannot be switched
 * off and says why: its icon is aria-disabled, so it stays reachable by keyboard and the reason is read out, and a click does
 * nothing) and delete (the trash icon, asked first; the default model has none and cannot be deleted). One model action runs
 * at a time and one update runs at a time, so a double click cannot send twice;
 * while one of the two runs the other cannot be started from this card. While the update runs, its icon is disabled
 * and busy and a status line says that it can take minutes and that leaving the page ends it. A refusal of the API is shown
 * above the list, in plain words, until the next action starts. When the card ends during the update, the request is dropped
 * and no dialog opens. Once a model became the default, and once the result dialog of an update closed (an update may make a model
 * the default), the card tells the app that the AI step may be done (KC_LLM_HOOKS.afterAiStep), e.g. so its next setup step can open.
 * The models of a shared provider (managed at a linked source) have no switch and no trash. A default of a shared provider follows
 * the source, so no other default is offered then.
 * Above the list a note says that the default model (the star) applies only to tasks without a model of their own and names the
 * declared tasks that fall back to it right now (no model chosen, or the chosen one cannot answer); a task that never falls back
 * (the speech tasks) is never named.
 * The header holds a search field ("Name eingeben" with an attached magnifier button, kc-list-search) that filters the list by model name in
 * this browser, with the commands beside it; the empty text still follows the whole list, and a filter that keeps nothing says so.
 * Inside a frame (windowAt set) adding opens the small window of the server's address; updating, the default model, the switch and
 * deleting open the own page.
 * @param windowAt - The server whose window takes the protected steps; null does them here
 * @param busyModelId - The model whose action is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last action or update; null when it worked
 * @param syncing - True while a model update runs
 * @param kept - The action that waits for the owner's proof; it is sent once more after it, without asking again whether to do it
 * @param addTone - The plus is marked (attention) while the list is loaded and empty and a provider exists, so adding is the next step
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { focusCardHeading } from '../../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { IconCommandTone, KC_LLM_HOOKS, KcIconCommandDirective, KcLinkedSourceLinkComponent, kcOnLinkedRefresh, kcSourceCardTitleKey } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { KcIconStarComponent } from '../../../core/icons';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KC_LARGE_DIALOG, KcConfirmDialogComponent } from '../../../core/dialog';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { filterByName } from '../../shared/filter-by-name.helper';
import { KcListSearchComponent } from '../../shared/list-search/kc-list-search.component';
import { LlmModel } from '../../shared/llm-model.interface';
import { ModelSyncOutcome } from '../../shared/model-sync-outcome.interface';
import { ModelSyncResult } from '../../shared/model-sync-result.interface';
import { LLM_DIALOG_KEEPS_INPUT, LlmDialogTitles } from '../../shared/llm-dialog.constants';
import { kcOwnPageOpener } from '../../../frame/own-page/kc-own-page-opener.helper';
import { kcLlmWindowAsker } from '../../shared/llm-window-asker.helper';
import { KC_LLM_NEW_REFERENCE, KC_LLM_SWITCH_OFF, KC_LLM_SWITCH_ON, KcLlmWindowSteps } from '../../shared/llm-window-step.constants';
import { KcAfterProof } from '../../../auth/step-up/kc-after-proof.interface';
import { KcKeptCall } from '../../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcLlmModelAddDialogComponent } from '../model-add-dialog/model-add-dialog.component';
import { MODEL_ICONS } from '../model-icons.constants';
import { KcLlmModelSyncResultDialogComponent } from '../model-sync-result-dialog/model-sync-result-dialog.component';

const DELETE_TITLE_KEY = 'ai-settings.model.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.model.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.model.delete';
const STATE_ON_KEY = 'ai-settings.model.state-on';
const STATE_OFF_KEY = 'ai-settings.model.state-off';
const STATE_ON_PROVIDER_OFF_KEY = 'ai-settings.model.state-on-provider-off';
const SWITCH_ON_KEY = 'ai-settings.model.switch-on-label';
const SWITCH_OFF_KEY = 'ai-settings.model.switch-off-label';
const SWITCH_OFF_BLOCKED_KEY = 'ai-settings.model.switch-off-blocked-label';

@Component({
  selector: 'kc-llm-models-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [KcListSearchComponent, TranslateModule, FaIconComponent, KcIconCommandDirective, KcIconStarComponent, KcExplanationComponent, KcLinkedSourceLinkComponent, KcStepUpAgainComponent],
  templateUrl: './kc-llm-models-card.component.html',
  styleUrl: './kc-llm-models-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmModelsCardComponent {
  protected readonly page = inject(LlmSettingsPageService);
  protected readonly sourceCardTitleKey = kcSourceCardTitleKey;
  protected readonly icons = MODEL_ICONS;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly destroyRef = inject(DestroyRef);
  private readonly hooks = inject(KC_LLM_HOOKS);
  private readonly syncButton = viewChild<ElementRef<HTMLButtonElement>>('syncButton');

  readonly windowAt = input<string | null>(null);
  private readonly ask = kcLlmWindowAsker(this.host);
  private readonly openOwnPage = kcOwnPageOpener();
  protected readonly syncing = this.page.modelSyncRunning;
  protected readonly busyModelId = signal<string | null>(null);
  protected readonly actionErrorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();
  protected readonly searchAbove = LlmLimits.SEARCH_ABOVE_ENTRIES;
  protected readonly term = signal('');
  protected readonly shownModels = computed(() => filterByName(this.page.models(), this.term(), (entry) => entry.modelName));
  protected readonly hasDefault = computed(() => this.page.models().some((model) => model.isDefault));
  constructor() {
    kcOnLinkedRefresh(() => this.page.load());
  }

  protected readonly defaultShared = computed(() =>
    this.page.models().some((model) => model.isDefault && model.isEnabled && this.sharedProviderIsOn(model.providerId)),
  );
  protected readonly defaultTasks = computed(() => this.page.tasks().filter((task) => task.fallbackToDefault !== false));
  protected readonly tasksWithoutOwnModel = computed(() =>
    this.defaultTasks().filter((task) => task.modelId === null || task.modelId !== task.effectiveModelId),
  );
  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.models().length === 0 && this.page.providers().length > 0 && !this.page.loading() && this.page.loadErrorKey() === null
      ? 'attention'
      : 'default',
  );

  protected providerName(providerId: string): string {
    return this.page.providers().find((provider) => provider.providerId === providerId)?.providerName ?? providerId;
  }

  private sharedProviderIsOn(providerId: string): boolean {
    return this.page.providers().some((provider) => provider.providerId === providerId && provider.isShared && provider.isEnabled);
  }

  protected providerIsShared(providerId: string): boolean {
    return this.page.providers().some((provider) => provider.providerId === providerId && provider.isShared);
  }

  protected providerIsOff(providerId: string): boolean {
    const provider = this.page.providers().find((candidate) => candidate.providerId === providerId);
    return provider !== undefined && !provider.isEnabled;
  }

  protected stateTitleKey(model: LlmModel): string {
    if (!model.isEnabled) return STATE_OFF_KEY;
    return this.providerIsOff(model.providerId) ? STATE_ON_PROVIDER_OFF_KEY : STATE_ON_KEY;
  }

  /** Inside a frame nothing is chosen or switched at a provider that is off: it is switched on first. */
  protected waitsForProvider(model: LlmModel): boolean {
    return this.windowAt() !== null && this.providerIsOff(model.providerId);
  }

  protected switchBlocked(model: LlmModel): boolean {
    return model.isDefault && model.isEnabled;
  }

  protected switchLabelKey(model: LlmModel): string {
    if (this.switchBlocked(model)) return SWITCH_OFF_BLOCKED_KEY;
    return model.isEnabled ? SWITCH_OFF_KEY : SWITCH_ON_KEY;
  }

  protected switchModel(model: LlmModel): void {
    if (this.switchBlocked(model) || this.waitsForProvider(model) || this.syncing()) return;
    this.sendSwitch(model, !model.isEnabled);
  }

  private sendSwitch(model: LlmModel, enabled: boolean): void {
    if (!this.begin(model)) return;
    const after = { key: enabled ? 'auth.step-up.after.model-on' : 'auth.step-up.after.model-off', params: { name: model.modelName } };
    const prefix = enabled ? KC_LLM_SWITCH_ON : KC_LLM_SWITCH_OFF;
    const step = { kind: KcLlmWindowSteps.MODEL_SWITCH, reference: prefix + model.id };
    this.finish(this.page.setModelEnabled(this.addressOf(model), enabled), () => this.sendSwitch(model, enabled), after, step);
  }

  protected sync(): void {
    if (this.syncing() || this.busyModelId() !== null) return;
    this.actionErrorKey.set(null);
    this.kept.drop();
    this.page
      .syncModels()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => this.showOutcome(outcome));
  }

  protected add(): void {
    const at = this.windowAt();
    if (at !== null) {
      this.ask(at, KcLlmWindowSteps.MODEL_ADD, KC_LLM_NEW_REFERENCE, () => this.page.load());
      return;
    }
    this.actionErrorKey.set(null);
    this.kept.drop();
    this.dialogs.open(KcLlmModelAddDialogComponent, { injector: this.injector, titleId: LlmDialogTitles.MODEL_ADD, ...LLM_DIALOG_KEEPS_INPUT });
  }

  // Inside a frame the database id names the model: an identifier with other characters does not pass the frame.
  private addressOf(model: LlmModel): string {
    return this.windowAt() === null ? model.modelId : model.id;
  }

  protected makeDefault(model: LlmModel): void {
    if (this.waitsForProvider(model)) return;
    if (!this.syncing()) this.sendDefault(model);
  }

  private sendDefault(model: LlmModel): void {
    if (!this.begin(model)) return;
    this.page
      .setDefaultModel(this.addressOf(model))
      .pipe(finalize(() => this.busyModelId.set(null)))
      .subscribe((key) => {
        const step = { kind: KcLlmWindowSteps.MODEL_DEFAULT, reference: model.id };
        this.show(key, () => this.sendDefault(model), { key: 'auth.step-up.after.model-default', params: { name: model.modelName } }, step);
        if (key === null) this.hooks.afterAiStep();
      });
  }

  protected remove(model: LlmModel): void {
    const at = this.windowAt();
    if (at !== null) {
      this.ask(at, KcLlmWindowSteps.MODEL_DELETE, model.id, () => this.page.load());
      return;
    }
    if (this.syncing() || !this.begin(model)) return;
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          messageKey: DELETE_MESSAGE_KEY,
          messageParams: { name: model.modelName },
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.host);
        this.delete(model);
      },
      () => this.busyModelId.set(null),
    );
  }

  private delete(model: LlmModel): void {
    this.finish(
      this.page.deleteModel(model.modelId),
      () => {
        if (this.begin(model)) this.delete(model);
      },
      { key: 'auth.step-up.after.model-delete', params: { name: model.modelName } },
    );
  }

  // A missing proof is no error to read: the step says what happens once it is given.
  private show(errorKey: string | null, repeat: () => void, after: KcAfterProof, step?: { kind: string; reference: string }): void {
    // Refused inside the frame: the protected window takes the step at once; afterwards the lists show what the server holds.
    const at = this.windowAt();
    if (at !== null && step !== undefined && (errorKey === AuthErrorKeys.PROOF_NEEDED || errorKey === AuthErrorKeys.OWN_PAGE)) {
      this.actionErrorKey.set(null);
      this.ask(at, step.kind, step.reference, () => this.page.load());
      return;
    }
    const proofWanted = errorKey === AuthErrorKeys.FRESH_SIGN_IN;
    this.actionErrorKey.set(proofWanted ? null : errorKey);
    if (proofWanted) this.kept.keep(repeat, after);
  }

  private showOutcome(outcome: ModelSyncOutcome): void {
    if (outcome.sessionEnded) return;
    if (outcome.result) {
      this.showResult(outcome.result);
      return;
    }
    const step = { kind: KcLlmWindowSteps.MODEL_SYNC, reference: KC_LLM_NEW_REFERENCE };
    this.show(outcome.errorKey, () => this.sync(), { key: 'auth.step-up.after.models-update' }, step);
    afterNextRender(() => this.focusSyncButton(), { injector: this.injector });
  }

  private showResult(result: ModelSyncResult): void {
    const dialog = this.dialogs.open(KcLlmModelSyncResultDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.MODEL_SYNC,
      size: KC_LARGE_DIALOG,
      configure: (shown) => shown.configure(result),
    });
    const closed = (): void => {
      this.focusSyncButton();
      this.hooks.afterAiStep();
    };
    dialog.result.then(closed, closed);
  }

  private focusSyncButton(): void {
    this.syncButton()?.nativeElement.focus();
  }

  private begin(model: LlmModel): boolean {
    if (this.busyModelId() !== null) return false;
    this.busyModelId.set(model.modelId);
    this.actionErrorKey.set(null);
    this.kept.drop();
    return true;
  }

  private finish(call: Observable<string | null>, repeat: () => void, after: KcAfterProof, step?: { kind: string; reference: string }): void {
    call.pipe(finalize(() => this.busyModelId.set(null))).subscribe((key) => this.show(key, repeat, after, step));
  }
}
