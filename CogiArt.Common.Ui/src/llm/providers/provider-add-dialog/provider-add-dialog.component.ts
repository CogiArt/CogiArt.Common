// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to add an AI provider: id (cannot be changed later), name, address, API version, priority, whether it needs a key,
 * the key and the enabled switch. A provider at a local address needs no key unless the owner ticks the box. The switch is off
 * while a needed key is missing and on for a provider without a key; a key typed shows it on (the server switches it on too).
 * After saving a key, or a switched-on provider without one, the dialog closes with its id, so the card fetches and tests its
 * models. The
 * entries are checked before they are sent, with the rules of the API; a refusal of the API is explained inside the dialog.
 * The key is write-only: it only passes into the request, the field is emptied before every request and stays empty after a
 * success, a failure or a cancel, and it is also emptied when the dialog is destroyed. Esc closes the dialog only while nothing is typed, and a click on
 * the backdrop never does, so typed input is not lost by accident; Cancel discards it. While
 * the save runs, the dialog cannot be closed or sent again, and it is no longer busy when it closes itself. When the session
 * ended (401) it closes without a text; when it is destroyed during the save, no confirmation follows. Open it with
 * KC_DIALOG_OPENER and the injector of the page, so it shares the page service.
 * @param providerId - The text of the id field
 * @param providerName - The text of the name field
 * @param baseUrl - The text of the address field
 * @param apiVersion - The text of the API version field
 * @param priorityText - The text of the priority field; parsed when it is sent
 * @param requiresApiKey - The provider needs an API key (the key field is hidden when it does not): the owner's tick, else false
 *   for a local address while no key is typed
 * @param apiKey - The text of the key field; never kept after a save
 * @param keyTyped - A key is typed that the save will store
 * @param enabledShown - What the enabled switch shows: on while a key is typed, else as the owner set it, else on without a key
 * @param unencryptedKey - The sentence for a typed address with plain http to another computer; null when there is none
 * @param addressHintKey - The text of the address rule: the app's switch for a key over plain http changes it
 * @param busy - True while the save runs
 * A save the API refuses for want of a fresh sign-in shows the step-up form below the dialog form; the typed key stays in its
 * field for this case only, and a confirmed step-up saves again.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { ProviderSaveOutcome } from '../../shared/provider-save-outcome.interface';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { parsePriority, providerAddErrorKey } from '../../shared/provider-entry.helper';
import { isLocalNetworkAddress, unencryptedHintKey } from '../../shared/provider-address.helper';
import { apiKeyIdentity } from '../api-key-identity.helper';
import { ProviderDialogClose } from '../provider-dialog-close.interface';
import { COMMON_SAVED_KEY, KC_NOTIFIER } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { KcPasswordInputComponent, KcUsernameHintComponent } from '../../../core/forms';
import { kcReportUnsavedInput } from '../../../core/unsaved-input/kc-report-unsaved-input.helper';

import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { kcForgetOnSessionEnd } from '../../../auth/shared/kc-forget-on-session-end.helper';
import { KcStepUpFormComponent } from '../../../auth/step-up/kc-step-up-form.component';
import { ProviderStepUpService } from '../step-up/provider-step-up.service';

const ADDRESS_HINT_KEY = 'ai-settings.provider.address-hint-add';
const ADDRESS_HINT_PLAIN_HTTP_KEY = 'ai-settings.provider.address-hint-add-plain-http';

@Component({
  selector: 'kc-llm-provider-add-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcPasswordInputComponent, KcUsernameHintComponent, KcExplanationComponent, KcStepUpFormComponent],
  providers: [ProviderStepUpService],
  templateUrl: './provider-add-dialog.component.html',
  styleUrl: './provider-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'closeOnEscape()' },
})
export class KcLlmProviderAddDialogComponent {
  private readonly page = inject(LlmSettingsPageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);
  readonly stepUp = inject(ProviderStepUpService);

  readonly idMaxLength = LlmLimits.PROVIDER_ID_MAX_LENGTH;
  readonly nameMaxLength = LlmLimits.PROVIDER_NAME_MAX_LENGTH;
  readonly addressMaxLength = LlmLimits.BASE_URL_MAX_LENGTH;
  readonly apiVersionMaxLength = LlmLimits.API_VERSION_MAX_LENGTH;
  readonly keyMaxLength = LlmLimits.API_KEY_MAX_LENGTH;
  readonly priorityRange = { min: LlmLimits.PRIORITY_MIN, max: LlmLimits.PRIORITY_MAX };

  readonly providerId = signal('');
  readonly providerName = signal('');
  readonly baseUrl = signal('');
  readonly apiVersion = signal('');
  readonly priorityText = signal(String(LlmLimits.PRIORITY_DEFAULT));
  readonly apiKey = signal('');
  private readonly requiresKeyChoice = signal<boolean | null>(null);
  private readonly enabledChoice = signal<boolean | null>(null);
  readonly requiresApiKey = computed(
    () => this.requiresKeyChoice() ?? !(this.apiKey() === '' && isLocalNetworkAddress(this.baseUrl())),
  );
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly keyEmptied = signal(false);

  readonly identity = computed(() => apiKeyIdentity(this.providerId().trim()));
  readonly keyTyped = computed(() => this.requiresApiKey() && this.apiKey().trim() !== '');
  readonly unencryptedKey = computed(() => unencryptedHintKey(this.baseUrl()));
  readonly addressHintKey = computed(() =>
    this.page.allowKeyOverPlainHttp() === true ? ADDRESS_HINT_PLAIN_HTTP_KEY : ADDRESS_HINT_KEY,
  );
  readonly enabledShown = computed(() => this.keyTyped() || (this.enabledChoice() ?? !this.requiresApiKey()));

  constructor() {
    kcReportUnsavedInput({ input: () => this.dirty() });
    kcForgetOnSessionEnd(() => this.apiKey() !== '', () => {
      this.apiKey.set('');
      this.stepUp.close();
    });
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
  }

  closeOnEscape(): void {
    if (!this.busy() && !this.dirty()) this.activeModal.dismiss();
  }

  private dirty(): boolean {
    return (
      [this.providerId(), this.providerName(), this.baseUrl(), this.apiVersion(), this.apiKey()].some((text) => text !== '') ||
      this.priorityText() !== String(LlmLimits.PRIORITY_DEFAULT) ||
      this.requiresKeyChoice() !== null ||
      this.enabledChoice() !== null
    );
  }

  toggleRequiresKey(checked: boolean): void {
    this.requiresKeyChoice.set(checked);
    if (!checked) {
      this.apiKey.set('');
    }
  }

  setEnabled(checked: boolean): void {
    this.enabledChoice.set(checked);
  }

  cancel(): void {
    this.apiKey.set('');
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const clientKey = this.clientCheckKey();
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      this.keyEmptied.set(false);
      return;
    }
    const form = {
      providerId: this.providerId(),
      providerName: this.providerName(),
      apiKey: this.requiresApiKey() ? this.apiKey() : '',
      requiresApiKey: this.requiresApiKey(),
      baseUrl: this.baseUrl(),
      apiVersion: this.apiVersion(),
      isEnabled: this.enabledShown(),
      priority: parsePriority(this.priorityText()) ?? LlmLimits.PRIORITY_DEFAULT,
    };
    const readyWithoutKey = !form.requiresApiKey && form.isEnabled;
    const keySavedFor = form.apiKey.trim() !== '' || readyWithoutKey ? form.providerId.trim() : null;
    if (form.apiKey !== '') this.requiresKeyChoice.set(true);
    this.keyEmptied.set(form.apiKey.trim() !== '');
    this.apiKey.set('');
    this.stepUp.close();
    this.busy.set(true);
    this.errorKey.set(null);
    const typedKey = form.apiKey;
    this.page
      .addProvider(form)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((outcome) => {
        this.busy.set(false);
        if (outcome.errorKey === AuthErrorKeys.FRESH_SIGN_IN) this.keepForRepeat(typedKey);
        this.finish(outcome, keySavedFor);
      });
  }

  steppedUp(): void {
    this.submit(new Event('submit'));
  }

  private keepForRepeat(typedKey: string): void {
    this.apiKey.set(typedKey);
    this.keyEmptied.set(false);
    this.stepUp.offer();
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(outcome: ProviderSaveOutcome, keySavedFor: string | null): void {
    if (outcome.saved) {
      this.notifier.success?.(COMMON_SAVED_KEY);
      const close: ProviderDialogClose = { keySavedFor };
      this.activeModal.close(close);
      return;
    }
    if (outcome.errorKey === null) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(outcome.errorKey);
  }

  private clientCheckKey(): string | null {
    return providerAddErrorKey({
      providerId: this.providerId(),
      providerName: this.providerName(),
      baseUrl: this.baseUrl(),
      requiresApiKey: this.requiresApiKey(),
      apiVersion: this.apiVersion(),
      priorityText: this.priorityText(),
    }, this.page.allowKeyOverPlainHttp() === true);
  }
}
