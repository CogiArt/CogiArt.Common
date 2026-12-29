// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Anbieter" of the AI settings: the AI providers with their address, whether a key is stored (the key itself is never
 * shown; a stored key the API can no longer read, e.g. after a change of the key ring, is marked as such with the text "key cannot
 * be read – enter it again" below the address, which opens the edit dialog of that provider, or is plain text while the
 * settings are locked) and whether they are switched on, both as icons with a tooltip and a hidden text, with one sentence about what a
 * cloud provider receives. The commands are icons: the plus in the header opens the dialog to add a provider, the magnifier next
 * to it opens the dialog that discovers known providers, the pencil of a
 * row opens the edit dialog, and the trash icon of a row deletes the provider after a question (its models are deleted with
 * it). The trash is off, with the reason as its tooltip, while a model of the provider is the default model. The dialogs share
 * the page service through the injector of this card. While a dialog saves, it cannot be closed (Esc, backdrop), except when
 * the app's opener lets it (e.g. the session has ended); it closes when the page ends. One action runs at a time, so a double click cannot send twice. A
 * refusal of the API is shown above the list, in plain words, until the next action starts. When the add or the edit dialog
 * saved a key, the card asks that provider for its models and tests them at once (the same model update as the button of the
 * models card, for this provider only) and shows the answer in the result dialog of the model update; when an update already
 * runs or it fails, the reason is shown above the list instead. After the result dialog of an update that followed a saved key (the
 * update may have made a model the default), the card tells the app that the AI step may be done (KC_LLM_HOOKS.afterAiStep, e.g. a
 * setup guide that may open now); never while the result dialog is still open. A confirmation (deleted) goes to KC_NOTIFIER.success when
 * the app offers one. Dialogs open through KC_DIALOG_OPENER.
 * Why the models of an imported provider could not be fetched stands below its address.
 * While providers come from a linked source, the list shows the shared ones and those in use here (a stored key, the default model, or
 * switched on without needing a key); the others stand, without a warning, in a closed part for a provider of this app only, which a
 * search that finds one of them opens.
 * A shared provider (managed at a linked source) is read-only: no pencil, no trash, a note with the source's name that links to it,
 * and an unreadable key is plain text.
 * While the provider settings are locked (KcLlmOptions.ProviderSettingsLocked on the server), the card shows only the list and a note: no plus, no magnifier,
 * no pencil and no trash, and no empty text that points to the hidden plus.
 * The header holds a search field ("Name eingeben" with an attached magnifier button, kc-list-search) that filters the list by provider name
 * in this browser, with the commands beside it; the empty text still follows the whole list, and a filter that keeps nothing says so.
 * Inside a frame (windowAt set) adding, editing and deleting open the small window of the server's address, where the key and the
 * proof are entered; discovering opens the own page.
 * @param windowAt - The server whose window takes the protected steps; null does them here
 * @param busyProviderId - The provider whose delete is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last delete; null when it worked
 * @param kept - The delete or model update that waits for the owner's proof; sent once more after it without asking again
 * @param defaultProviderIds - The ids of the providers that own the default model
 * @param addTone - The plus is marked (attention) while the list is loaded and empty, so adding is the next step
 */
import { NgTemplateOutlet } from '@angular/common';
import { kcDisplayAddress } from '../../../core/address/kc-display-address.helper';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, signal } from '@angular/core';
import { focusCardHeading } from '../../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { IconCommandTone, KC_LLM_HOOKS, KC_NOTIFIER, KcIconCommandDirective, kcSourceCardTitleKey } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KC_LARGE_DIALOG, KcConfirmDialogComponent } from '../../../core/dialog';
import { KcAfterProof } from '../../../auth/step-up/kc-after-proof.interface';
import { KcKeptCall } from '../../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcLlmModelSyncResultDialogComponent } from '../../models/model-sync-result-dialog/model-sync-result-dialog.component';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { PROVIDER_LOCAL_KEY, providerLocationKey } from '../../shared/provider-location-key.helper';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { filterByName } from '../../shared/filter-by-name.helper';
import { safeWebAddress } from '../../../core/web-address/safe-web-address.helper';
import { KcListSearchComponent } from '../../shared/list-search/kc-list-search.component';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { ModelSyncOutcome } from '../../shared/model-sync-outcome.interface';
import { LLM_DIALOG_KEEPS_INPUT, LlmDialogTitles, LlmProviderDeleteTexts } from '../../shared/llm-dialog.constants';
import { kcLlmWindowAsker } from '../../shared/llm-window-asker.helper';
import { KC_LLM_NEW_REFERENCE, KcLlmWindowSteps } from '../../shared/llm-window-step.constants';
import { KcLlmProviderAddDialogComponent } from '../provider-add-dialog/provider-add-dialog.component';
import { ProviderDialogClose } from '../provider-dialog-close.interface';
import { KcLlmProviderDiscoverDialogComponent } from '../provider-discover-dialog/provider-discover-dialog.component';
import { KcLlmProviderEditDialogComponent } from '../provider-edit-dialog/provider-edit-dialog.component';
import { PROVIDER_ICONS } from '../provider-icons.constants';

const DELETED_KEY = 'ai-settings.provider.deleted';

@Component({
  selector: 'kc-llm-providers-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [NgTemplateOutlet, KcListSearchComponent, TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcStepUpAgainComponent],
  templateUrl: './kc-llm-providers-card.component.html',
  styleUrl: './kc-llm-providers-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmProvidersCardComponent {
  protected readonly displayAddress = kcDisplayAddress;
  protected readonly page = inject(LlmSettingsPageService);
  protected readonly sourceCardTitleKey = kcSourceCardTitleKey;
  protected readonly icons = PROVIDER_ICONS;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly llmHooks = inject(KC_LLM_HOOKS);
  readonly windowAt = input<string | null>(null);
  private readonly ask = kcLlmWindowAsker(this.host);

  protected readonly busyProviderId = signal<string | null>(null);
  /** The provider whose switch-off is being asked about in its row. */
  protected readonly switching = signal<string | null>(null);
  protected readonly actionErrorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();
  protected readonly term = signal('');
  protected readonly shownProviders = computed(() => filterByName(this.page.providers(), this.term(), (entry) => entry.providerName));
  private readonly connected = computed(() => this.page.managedSource() !== null || this.page.providers().some((entry) => entry.isShared));
  protected readonly listedProviders = computed(() => this.shownProviders().filter((entry) => !this.connected() || this.inUse(entry)));
  protected readonly otherProviders = computed(() => this.shownProviders().filter((entry) => this.connected() && !this.inUse(entry)));
  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.providers().length === 0 && !this.page.loading() && this.page.loadErrorKey() === null ? 'attention' : 'default',
  );
  protected readonly defaultProviderIds = computed(
    () => new Set(this.page.models().filter((model) => model.isDefault).map((model) => model.providerId)),
  );

  protected readonly managedAddress = safeWebAddress;
  protected readonly locationKey = providerLocationKey;
  protected readonly localKey = PROVIDER_LOCAL_KEY;
  protected readonly searchAbove = LlmLimits.SEARCH_ABOVE_ENTRIES;

  private inUse(provider: LlmProvider): boolean {
    return (
      provider.isShared ||
      provider.hasApiKey ||
      provider.keyUnreadable ||
      (!provider.requiresApiKey && provider.isEnabled) ||
      this.defaultProviderIds().has(provider.providerId)
    );
  }

  protected add(): void {
    const at = this.windowAt();
    if (at !== null) {
      this.ask(at, KcLlmWindowSteps.PROVIDER_ADD, KC_LLM_NEW_REFERENCE, () => this.page.load());
      return;
    }
    this.actionErrorKey.set(null);
    this.kept.drop();
    const dialog = this.dialogs.open(KcLlmProviderAddDialogComponent, { injector: this.injector, titleId: LlmDialogTitles.PROVIDER_ADD, ...LLM_DIALOG_KEEPS_INPUT });
    dialog.result.then((close: unknown) => this.syncAfterKeySaved(close), () => undefined);
  }

  protected discover(): void {
    this.actionErrorKey.set(null);
    this.kept.drop();
    this.dialogs.open(KcLlmProviderDiscoverDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.PROVIDER_DISCOVER,
      size: KC_LARGE_DIALOG,
    });
  }

  protected edit(provider: LlmProvider): void {
    const at = this.windowAt();
    if (at !== null) {
      this.ask(at, KcLlmWindowSteps.PROVIDER_EDIT, provider.providerId, () => this.page.load());
      return;
    }
    this.kept.drop();
    const dialog = this.dialogs.open(KcLlmProviderEditDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.PROVIDER_EDIT,
      ...LLM_DIALOG_KEEPS_INPUT,
      configure: (shown) => shown.configure(provider),
    });
    dialog.result.then((close: unknown) => this.syncAfterKeySaved(close), () => undefined);
  }

  // Switching off takes no proof, so beside a window it is done here; switching on stays in the window.
  protected switchOff(provider: LlmProvider): void {
    this.busyProviderId.set(provider.providerId);
    this.actionErrorKey.set(null);
    this.kept.drop();
    this.page
      .saveProvider(provider, {
        providerName: provider.providerName,
        apiKey: '',
        clearApiKey: false,
        requiresApiKey: provider.requiresApiKey,
        baseUrl: provider.baseUrl ?? '',
        apiVersion: provider.apiVersion ?? '',
        priority: provider.priority,
        isEnabled: false,
      })
      .pipe(finalize(() => this.busyProviderId.set(null)))
      .subscribe((outcome) => {
        this.switching.set(null);
        focusCardHeading(this.host);
        this.actionErrorKey.set(outcome.errorKey);
      });
  }

  protected remove(provider: LlmProvider): void {
    if (this.busyProviderId() !== null || this.defaultProviderIds().has(provider.providerId)) return;
    const at = this.windowAt();
    if (at !== null) {
      this.ask(at, KcLlmWindowSteps.PROVIDER_DELETE, provider.providerId, () => this.page.load());
      return;
    }
    this.busyProviderId.set(provider.providerId);
    this.actionErrorKey.set(null);
    this.kept.drop();
    if (this.page.proofPerChange()) {
      focusCardHeading(this.host);
      this.delete(provider);
      return;
    }
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          ...LlmProviderDeleteTexts,
          messageParams: { name: provider.providerName },
        }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.host);
        this.delete(provider);
      },
      () => this.busyProviderId.set(null),
    );
  }

  private syncAfterKeySaved(close: unknown): void {
    const providerId = (close as ProviderDialogClose | null | undefined)?.keySavedFor ?? null;
    if (providerId === null) return;
    // A saved key can move the row out of the closed part, and the button that opened the dialog goes with it.
    focusCardHeading(this.host);
    this.sync(providerId);
  }

  private sync(providerId: string): void {
    this.actionErrorKey.set(null);
    this.kept.drop();
    this.page
      .syncProviderModels(providerId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => this.showSyncOutcome(providerId, outcome));
  }

  // A missing proof is no error to read: the step says what happens once it is given.
  private show(errorKey: string | null, repeat: () => void, after: KcAfterProof): void {
    const proofWanted = errorKey === AuthErrorKeys.FRESH_SIGN_IN;
    this.actionErrorKey.set(proofWanted ? null : errorKey);
    if (proofWanted) this.kept.keep(repeat, after);
  }

  private showSyncOutcome(providerId: string, outcome: ModelSyncOutcome): void {
    if (outcome.sessionEnded) return;
    if (outcome.result === null) {
      const name = this.page.providers().find((entry) => entry.providerId === providerId)?.providerName ?? providerId;
      this.show(outcome.errorKey, () => this.sync(providerId), { key: 'auth.step-up.after.provider-models-update', params: { name } });
      return;
    }
    const result = outcome.result;
    const dialog = this.dialogs.open(KcLlmModelSyncResultDialogComponent, {
      injector: this.injector,
      titleId: LlmDialogTitles.MODEL_SYNC,
      size: KC_LARGE_DIALOG,
      configure: (shown) => shown.configure(result),
    });
    const aiStepDone = (): void => this.llmHooks.afterAiStep();
    dialog.result.then(aiStepDone, aiStepDone);
  }

  private delete(provider: LlmProvider): void {
    const proofPerChange = this.page.proofPerChange();
    this.page
      .deleteProvider(provider.providerId, proofPerChange ? provider.providerName : undefined)
      .pipe(finalize(() => this.busyProviderId.set(null)))
      .subscribe((key) => {
        // There the dialog was the question itself: a no to it leaves nothing to repeat.
        if (proofPerChange && key === AuthErrorKeys.PROOF_NEEDED) return;
        this.show(key, () => {
          if (this.busyProviderId() !== null) return;
          this.busyProviderId.set(provider.providerId);
          this.actionErrorKey.set(null);
          this.delete(provider);
        }, { key: 'auth.step-up.after.provider-delete', params: { name: provider.providerName } });
        if (key === null) {
          this.notifier.success?.(DELETED_KEY);
        }
      });
  }
}
