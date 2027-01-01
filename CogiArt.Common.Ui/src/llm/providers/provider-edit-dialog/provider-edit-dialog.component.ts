// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change one AI provider: name, address, API version, priority, whether it needs a key, the key and the enabled
 * switch (the id cannot be changed). The entries are checked before they are sent. The key is write-only: the field is empty when
 * the dialog opens (the server never returns a stored key), is emptied before every request and stays empty after a
 * success, a failure or a cancel, and an empty field keeps the stored key. A changed scheme, server or port makes the
 * server delete the stored key; the dialog warns before that happens, and also says so while "needs a key" is off for a provider
 * that holds a key (the server deletes the key when it is saved without the need). The address is checked with the one endpoint
 * rule of the API: https, or http to the computer running the app, or http to another computer only without a key; a blank address checks the
 * stored one. The key is also emptied when the dialog is destroyed. Esc closes the dialog only while nothing is changed, and a
 * click on the backdrop never does, so typed input is not lost by accident; Cancel discards it. While
 * the save runs, the dialog cannot be closed or sent again (cancel is off and the opener refuses a dismiss), and it is no
 * longer busy when it closes itself. When the session ended (401) it closes without a text; when it is destroyed during the
 * save (also when the page ends), no confirmation follows. A successful save closes with the id of the provider when a key was saved
 * (ProviderDialogClose), so the card fetches and tests its models at once. Open it with KC_DIALOG_OPENER and the injector of the page, so it shares
 * the page service.
 * @param provider - The provider that is edited, set by configure()
 * @param identity - The hidden user name next to the key field: the fixed text api-key: and the provider id, never the owner
 * @param providerName - The text of the name field
 * @param apiKey - The text of the key field; never kept after a save
 * @param clearKey - "Delete the stored key" is checked (the key field is hidden then)
 * @param baseUrl - The text of the address field
 * @param unencryptedKey - The sentence for that address with plain http to another computer; null when there is none
 * @param apiVersion - The text of the API version field
 * @param priorityText - The text of the priority field; parsed when it is sent
 * @param requiresApiKey - The provider needs an API key (the key field and "delete the stored key" are hidden and the typed
 * key is wiped when it does not)
 * @param isEnabled - The enabled switch as the owner set it
 * @param keyTyped - A key is typed that the save will store; saving it switches the provider on (the server does so too)
 * @param enabledShown - What the enabled switch shows: on while a key is typed, else as the owner set it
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
import { PROVIDER_ADDRESS_REQUIRED_KEY } from '../../shared/llm-error-keys.constants';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { ProviderSaveOutcome } from '../../shared/provider-save-outcome.interface';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { endpointChanged, unencryptedHintKey } from '../../shared/provider-address.helper';
import { parsePriority, providerAddressErrorKey, providerCommonErrorKey } from '../../shared/provider-entry.helper';
import { apiKeyIdentity } from '../api-key-identity.helper';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { ProviderForm } from '../../shared/provider-form.interface';
import { ProviderDialogClose } from '../provider-dialog-close.interface';
import { COMMON_SAVED_KEY, KC_NOTIFIER } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { KcPasswordInputComponent, KcUsernameHintComponent } from '../../../core/forms';
import { kcReportUnsavedInput } from '../../../core/unsaved-input/kc-report-unsaved-input.helper';

import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { kcForgetOnSessionEnd } from '../../../auth/shared/kc-forget-on-session-end.helper';
import { KcStepUpFormComponent } from '../../../auth/step-up/kc-step-up-form.component';
import { ProviderStepUpService } from '../step-up/provider-step-up.service';

const ADDRESS_HINT_KEY = 'ai-settings.provider.address-hint';
const ADDRESS_HINT_PLAIN_HTTP_KEY = 'ai-settings.provider.address-hint-plain-http';

@Component({
  selector: 'kc-llm-provider-edit-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcPasswordInputComponent, KcUsernameHintComponent, KcExplanationComponent, KcStepUpFormComponent],
  providers: [ProviderStepUpService],
  templateUrl: './provider-edit-dialog.component.html',
  styleUrl: './provider-edit-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'closeOnEscape()' },
})
export class KcLlmProviderEditDialogComponent {
  private readonly page = inject(LlmSettingsPageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);
  readonly stepUp = inject(ProviderStepUpService);

  readonly keyMaxLength = LlmLimits.API_KEY_MAX_LENGTH;
  readonly addressMaxLength = LlmLimits.BASE_URL_MAX_LENGTH;
  readonly nameMaxLength = LlmLimits.PROVIDER_NAME_MAX_LENGTH;
  readonly apiVersionMaxLength = LlmLimits.API_VERSION_MAX_LENGTH;
  readonly priorityRange = { min: LlmLimits.PRIORITY_MIN, max: LlmLimits.PRIORITY_MAX };

  readonly provider = signal<LlmProvider | null>(null);
  readonly providerName = signal('');
  readonly apiKey = signal('');
  readonly clearKey = signal(false);
  readonly baseUrl = signal('');
  readonly apiVersion = signal('');
  readonly priorityText = signal(String(LlmLimits.PRIORITY_DEFAULT));
  readonly requiresApiKey = signal(true);
  readonly isEnabled = signal(true);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly keyEmptied = signal(false);

  readonly identity = computed(() => apiKeyIdentity(this.provider()?.providerId ?? ''));
  readonly showAddressWarning = computed(() => {
    const provider = this.provider();
    return (
      provider !== null &&
      provider.hasApiKey &&
      !this.clearKey() &&
      this.apiKey().trim() === '' &&
      endpointChanged(provider.baseUrl, this.baseUrl())
    );
  });

  readonly showKeyDeleteHint = computed(() => this.provider()?.hasApiKey === true && !this.requiresApiKey());
  readonly keyTyped = computed(() => this.requiresApiKey() && !this.clearKey() && this.apiKey().trim() !== '');
  readonly unencryptedKey = computed(() => unencryptedHintKey(this.baseUrl()));
  readonly addressHintKey = computed(() =>
    this.page.allowKeyOverPlainHttp() === true ? ADDRESS_HINT_PLAIN_HTTP_KEY : ADDRESS_HINT_KEY,
  );
  readonly enabledShown = computed(() => this.isEnabled() || this.keyTyped());

  constructor() {
    kcReportUnsavedInput({ input: () => this.dirty() });
    kcForgetOnSessionEnd(() => this.apiKey() !== '', () => {
      this.apiKey.set('');
      this.stepUp.close();
    });
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
  }

  private dirty(): boolean {
    const stored = this.provider();
    if (stored === null) return false;
    return (
      this.apiKey() !== '' ||
      this.clearKey() ||
      this.providerName() !== stored.providerName ||
      this.baseUrl() !== (stored.baseUrl ?? '') ||
      this.apiVersion() !== (stored.apiVersion ?? '') ||
      this.priorityText() !== String(stored.priority) ||
      this.requiresApiKey() !== stored.requiresApiKey ||
      this.isEnabled() !== stored.isEnabled
    );
  }

  closeOnEscape(): void {
    if (!this.busy() && !this.dirty()) this.activeModal.dismiss();
  }

  configure(provider: LlmProvider): void {
    this.provider.set(provider);
    this.providerName.set(provider.providerName);
    this.baseUrl.set(provider.baseUrl ?? '');
    this.apiVersion.set(provider.apiVersion ?? '');
    this.priorityText.set(String(provider.priority));
    this.requiresApiKey.set(provider.requiresApiKey);
    this.isEnabled.set(provider.isEnabled);
  }

  toggleClearKey(checked: boolean): void {
    this.clearKey.set(checked);
    if (checked) {
      this.apiKey.set('');
    }
  }

  toggleRequiresKey(checked: boolean): void {
    this.requiresApiKey.set(checked);
    if (!checked) {
      this.apiKey.set('');
    }
  }

  steppedUp(): void {
    this.submit(new Event('submit'));
  }

  private keepForRepeat(typedKey: string): void {
    this.apiKey.set(typedKey);
    this.keyEmptied.set(false);
    this.stepUp.offer();
  }

  cancel(): void {
    this.apiKey.set('');
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const provider = this.provider();
    if (this.busy() || provider === null) return;
    const clientKey = this.clientCheckKey(provider);
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      this.keyEmptied.set(false);
      return;
    }
    const form: ProviderForm = {
      providerName: this.providerName(),
      apiKey: this.requiresApiKey() ? this.apiKey() : '',
      clearApiKey: this.clearKey(),
      requiresApiKey: this.requiresApiKey(),
      baseUrl: this.baseUrl(),
      apiVersion: this.apiVersion(),
      priority: parsePriority(this.priorityText()) ?? LlmLimits.PRIORITY_DEFAULT,
      isEnabled: this.isEnabled(),
    };
    const keySavedFor = form.apiKey.trim() !== '' && !form.clearApiKey ? provider.providerId : null;
    this.keyEmptied.set(form.apiKey.trim() !== '');
    this.apiKey.set('');
    this.stepUp.close();
    this.busy.set(true);
    this.errorKey.set(null);
    const typedKey = form.apiKey;
    this.page
      .saveProvider(provider, form)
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

  private clientCheckKey(provider: LlmProvider): string | null {
    const common = providerCommonErrorKey({
      providerName: this.providerName(),
      apiVersion: this.apiVersion(),
      priorityText: this.priorityText(),
    });
    if (common !== null) return common;
    const address = this.baseUrl().trim() || (provider.baseUrl ?? '');
    return address === '' ? PROVIDER_ADDRESS_REQUIRED_KEY : providerAddressErrorKey(address, this.requiresApiKey(), this.page.allowKeyOverPlainHttp() === true);
  }
}
