// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Settings from another app" (titled "Shared sign-in and settings" where the app signs in at the house) of a linked app (kc-app-link-source-card): connect with the code of the source app, see in a
 * preview what "Use these" does, apply it, check now and disconnect. Opening the card reads the state and, when linked, asks the
 * source once (POST refresh). The code is read from the password field when sent and the field is cleared at once. It is then
 * held in the card's memory only until this one connect ends: when it asks for a fresh sign-in, the confirmed step-up sends it again,
 * so it is not pasted twice. It is dropped on success, on any other failure, when no step-up form can be offered, on Cancel, on a
 * newer code, on Disconnect and with the card. It is never put back into the field. A link that must be connected again takes a new code directly, Disconnect stays possible; afterwards a hint
 * asks to remove the old entry at the source. Connecting or applying refused for a missing fresh sign-in shows the step-up form (after Use these the owner repeats the action; a connect repeats itself). The preview names the
 * source's address beside the name it chose itself. While active, entries that wait for a confirmation offer the preview, and an own default model the source would replace
 * is asked about (take the source's or keep the current one). Before Use these the card says that speech input follows the source
 * too and audio may go to its service. Placed inside kc-llm-settings-section (the card is
 * found by no one else), it tells the AI page which app manages the shared providers and reloads its lists after every change;
 * it also works alone. Where the app signs in at the house the card takes no code, because connecting needs a proof that itself needs the
 * connection: it says who connects the app, and the question before Disconnect says that nobody can sign in afterwards. It registers
 * with the page while it exists, so an empty AI page can point to it by its title, and tells every other text that names it
 * (kcShownSourceCardTitleKey). To put it before the providers, give it the attribute kcBeforeProviders. An app switches the card on by placing it (its API maps the linked routes of AppLink).
 * @param status - The link as the API last answered; null before the first answer
 * @param preview - What applying would do; null when not loaded
 * @param busy - A call is running or its question is open
 * @param errorKey - i18n key of a failure; null when there is none
 * @param heldCode - The code of the connect that waits for a fresh sign-in or is running; null otherwise
 * @param stillListedIn - The source that still lists this app after a disconnect it was not told of; null otherwise
 */
import { kcDisplayAddress } from '../../core/address/kc-display-address.helper';
import { ElementRef, afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, Injector, OnInit, signal } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { HttpStatus, injectErrorHandledByApp, KcTimestampPipe, statusOf } from '../../core';
import { kcHouseTextKey } from '../../auth/shared/house-text-key.helper';
import { kcForgetOnSessionEnd } from '../../auth/shared/kc-forget-on-session-end.helper';
import { SessionStateService } from '../../auth/shared/session-state.service';
import { kcSourceCardTitleKey } from '../../core/linked/kc-source-card-title.helper';
import { setKcShownSourceCardTitleKey } from '../../core/linked/kc-source-card.state';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { LanguageService } from '../../language';
import { LlmSettingsPageService } from '../../llm/page/llm-settings-page.service';
import { safeWebAddress } from '../../core/web-address/safe-web-address.helper';
import { AppLinkDefaultQuestion } from '../shared/app-link-default-question.interface';
import { AppLinkEntry } from '../shared/app-link-entry.interface';
import { AppLinkEntryKind } from '../shared/app-link-entry-kind.type';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import {
  APP_LINK_ALREADY_CONNECTED_KEY,
  APP_LINK_CODE_MISSING_KEY,
  APP_LINK_NOT_CONNECTED_KEY,
  APP_LINK_PREVIEW_OUTDATED_KEY,
} from '../shared/app-link-error-keys.constants';
import { AppLinkPreview } from '../shared/app-link-preview.interface';
import { AppLinkProblem } from '../shared/app-link-problem.type';
import { AppLinkStatus } from '../shared/app-link-status.interface';
import { AppLinkRestingProvider } from '../shared/app-link-resting-provider.interface';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { DataAppLinkService } from '../shared/data-app-link.service';
import { KcLinkedPictureService } from '../shared/kc-linked-picture.service';
import { APP_LINK_STEP_UP_DONE_KEY } from '../shared/app-link-step-up.constants';
import { AppLinkStepUpService } from '../shared/app-link-step-up.service';
import { KcStepUpFormComponent } from '../../auth/step-up/kc-step-up-form.component';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

type View = 'loading' | 'connect' | 'reconnect' | 'preview' | 'active';

const ENTRY_KEYS: Readonly<Record<AppLinkEntryKind, string>> = {
  Shared: 'app-link.source.entry.shared',
  Replaces: 'app-link.source.entry.replaces',
  OnlyHere: 'app-link.source.entry.only-here',
  AddressRefused: 'app-link.source.entry.address-refused',
  Removed: 'app-link.source.entry.removed',
  NotAccepted: 'app-link.source.entry.not-accepted',
  AwaitsConfirmation: 'app-link.source.entry.awaits-confirmation',
};

const PROBLEM_KEYS: Readonly<Record<AppLinkProblem, string | null>> = {
  None: null,
  Unreachable: 'app-link.source.problem.unreachable',
  Refused: 'app-link.source.problem.refused',
  Unreadable: 'app-link.source.problem.unreadable',
  ReconnectNeeded: 'app-link.source.problem.reconnect-needed',
  ApplyFailed: 'app-link.source.problem.apply-failed',
};

const ATTENTION_KINDS: readonly AppLinkEntryKind[] = ['AwaitsConfirmation', 'OnlyHere', 'AddressRefused', 'Removed', 'NotAccepted'];
const LIST_SEPARATOR = ', ';
const MANAGED_IN_KEY = 'app-link.source.managed-in';
const CONNECTED_TO_KEY = 'app-link.source.connected-to';
const RECONNECT_AT_HOUSE_KEY = 'app-link.source.problem.reconnect-needed-house';
const DISCONNECT_AT_HOUSE_KEY = 'app-link.source.disconnect-message-house';
const DISCONNECT_DIALOG = {
  titleKey: 'app-link.source.disconnect-title',
  messageKey: 'app-link.source.disconnect-message',
  confirmKey: 'app-link.source.disconnect',
};

const FOCUS_ORDER: readonly string[] = [
  '#kc-step-up-password',
  '#kc-app-link-code-input',
  '#kc-app-link-apply',
  '#kc-app-link-show-preview',
  '#kc-app-link-preview-reload',
  '#kc-app-link-refresh',
];

@Component({
  selector: 'kc-app-link-source-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, NgTemplateOutlet, KcTimestampPipe, KcStepUpFormComponent],
  providers: [AppLinkStepUpService],
  templateUrl: './kc-app-link-source-card.component.html',
  styleUrl: './kc-app-link-source-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppLinkSourceCardComponent implements OnInit {
  protected readonly displayAddress = kcDisplayAddress;
  private readonly api = inject(DataAppLinkService);
  private readonly page = inject(LlmSettingsPageService, { optional: true });
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly linkedPicture = inject(KcLinkedPictureService);
  protected readonly language = inject(LanguageService).language;

  protected readonly stepUp = inject(AppLinkStepUpService);
  private readonly session = inject(SessionStateService);
  protected readonly atHouse = computed(() => this.session.state()?.signInAtHouse === true);
  protected readonly titleKey = computed(() => kcSourceCardTitleKey(this.atHouse()));

  protected readonly reconnected = signal(false);
  protected readonly stillListedIn = signal<string | null>(null);
  protected readonly status = signal<AppLinkStatus | null>(null);
  protected readonly preview = signal<AppLinkPreview | null>(null);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  private readonly heldCode = signal<string | null>(null);
  protected readonly holdsCode = computed(() => this.heldCode() !== null);
  protected readonly locked = computed(() => this.page?.providerSettingsLocked() === true);
  protected readonly codeTyped = signal(false);
  protected readonly view = computed<View>(() => {
    const status = this.status();
    if (status === null) return 'loading';
    if (status.state === 'None' || status.state === 'Revoked') return 'connect';
    if (status.problem === 'ReconnectNeeded') return 'reconnect';
    return status.state === 'Preview' ? 'preview' : 'active';
  });
  protected readonly sourceName = computed(() => this.status()?.sourceName ?? '');
  protected readonly sourceAddress = computed(() => safeWebAddress(this.status()?.sourceAddress ?? null));
  protected readonly problemKey = computed(() =>
    this.atHouse() && this.view() === 'reconnect' ? RECONNECT_AT_HOUSE_KEY : PROBLEM_KEYS[this.status()?.problem ?? 'None'],
  );
  private readonly revoked = computed(() => this.status()?.state === 'Revoked');
  protected readonly notConnectedKey = computed(() =>
    this.revoked() ? 'auth.house.link-ended' : kcHouseTextKey('auth.house.not-linked', this.sourceName()),
  );
  protected readonly attention = computed(
    () => this.status()?.notes.providers.filter((entry) => ATTENTION_KINDS.includes(entry.kind)) ?? [],
  );

  protected readonly keptAfterEnd = computed(() => this.joined(this.status()?.notes.keptUntilShared ?? []));
  protected readonly awaitsConfirmation = computed(() => this.attention().some((entry) => entry.kind === 'AwaitsConfirmation'));
  protected readonly sourceNameKey = computed(() => (this.status()?.state === 'Preview' ? CONNECTED_TO_KEY : MANAGED_IN_KEY));

  private readonly asksForCode = computed(() => !this.locked() && !this.atHouse() && (this.view() === 'connect' || this.view() === 'reconnect'));

  private followsFocus = false;
  private again: (() => void) | null = null;
  private readonly root = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    kcReportUnsavedInput({ input: () => this.heldCode() !== null || (this.codeTyped() && this.asksForCode()) });
    kcForgetOnSessionEnd(() => this.heldCode() !== null || this.codeTyped(), () => {
      if (this.heldCode() !== null) this.stepUp.close();
      this.dropCode();
      this.forgetTypedCode();
    });
    effect(() => setKcShownSourceCardTitleKey(this.titleKey()));
  }

  ngOnInit(): void {
    this.page?.setSourceCard(this.titleKey());
    this.destroyRef.onDestroy(() => {
      this.dropCode();
      this.page?.setSourceCard(null);
      setKcShownSourceCardTitleKey(null);
    });
    this.run(this.api.status(), (status) => {
      this.accept(status);
      if (status.state === 'Preview' || status.state === 'Active') this.checkOnOpen();
    });
  }

  protected entryKey(entry: AppLinkEntry): string {
    return ENTRY_KEYS[entry.kind];
  }

  protected joined(names: readonly string[]): string {
    return names.join(LIST_SEPARATOR);
  }

  protected connect(input: HTMLInputElement): void {
    if (this.busy()) return;
    this.followsFocus = true;
    const code = input.value.trim();
    input.value = '';
    this.codeTyped.set(false);
    this.errorKey.set(null);
    if (code === '') {
      this.errorKey.set(APP_LINK_CODE_MISSING_KEY);
      return;
    }
    this.sendConnect(code);
  }

  protected cancelConnect(): void {
    this.followsFocus = true;
    this.keepFocus();
    this.dropCode();
    this.stepUp.close();
    this.errorKey.set(null);
  }

  private sendConnect(code: string): void {
    const reconnecting = this.view() === 'reconnect';
    this.stepUp.close();
    this.heldCode.set(code);
    this.run(
      this.api.connect(code),
      (status) => {
        this.dropCode();
        this.reconnected.set(reconnecting);
        this.stillListedIn.set(null);
        this.accept(status);
        this.loadPreview();
      },
      (key) => {
        if (key === APP_LINK_ALREADY_CONNECTED_KEY) this.reread();
      },
      () => this.dropCode(),
    );
  }

  protected apply(): void {
    const preview = this.preview();
    if (preview === null || this.busy()) return;
    this.followsFocus = true;
    this.errorKey.set(null);
    this.dropCode();
    this.stepUp.close();
    this.run(
      this.api.apply(preview.contentTag),
      (status) => {
        this.accept(status);
        this.page?.load();
      },
      (key) => {
        if (key === APP_LINK_PREVIEW_OUTDATED_KEY) this.loadPreview();
        if (key === APP_LINK_NOT_CONNECTED_KEY) this.reread();
      },
    );
  }

  protected loadPreview(): void {
    const view = this.view();
    if (view !== 'preview' && view !== 'active') return;
    this.preview.set(null);
    this.run(
      this.api.preview(),
      (preview) => this.preview.set(preview),
      (key) => {
        if (key === APP_LINK_NOT_CONNECTED_KEY) this.reread();
      },
    );
  }

  protected answerDefault(question: AppLinkDefaultQuestion, adopt: boolean): void {
    if (this.busy()) return;
    this.followsFocus = true;
    this.errorKey.set(null);
    this.stepUp.close();
    this.run(
      this.api.answerDefault(question.modelId, question.provider, question.host, adopt),
      (status) => {
        this.accept(status);
        this.page?.load();
      },
      (key, error) => {
        if (authFailure(error).freshSignInRequired) this.again = () => this.answerDefault(question, adopt);
        if (key === APP_LINK_PREVIEW_OUTDATED_KEY || key === APP_LINK_NOT_CONNECTED_KEY) this.reread();
      },
    );
  }

  protected confirmHost(provider: AppLinkRestingProvider): void {
    if (this.busy()) return;
    this.errorKey.set(null);
    this.stepUp.close();
    this.run(
      this.api.confirmHost(provider.providerId, provider.host, provider.name),
      (status) => {
        this.accept(status);
        this.page?.load();
      },
      (key) => {
        if (key === APP_LINK_PREVIEW_OUTDATED_KEY || key === APP_LINK_NOT_CONNECTED_KEY) this.reread();
      },
    );
  }

  protected refresh(): void {
    if (this.busy()) return;
    this.followsFocus = true;
    this.errorKey.set(null);
    this.check();
  }

  protected disconnect(): void {
    if (this.busy()) return;
    this.followsFocus = true;
    this.busy.set(true);
    this.errorKey.set(null);
    const question = this.atHouse() && !this.revoked() ? { ...DISCONNECT_DIALOG, messageKey: DISCONNECT_AT_HOUSE_KEY } : DISCONNECT_DIALOG;
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) => confirm.configure({ ...question, messageParams: { name: this.sourceName() } }),
    });
    dialog.result.then(
      () => this.sendDisconnect(),
      () => this.busy.set(false),
    );
  }

  private sendDisconnect(): void {
    this.busy.set(false);
    this.dropCode();
    this.stepUp.close();
    const name = this.sourceName();
    this.run(
      this.api.disconnect(),
      (stillListed) => {
        this.forgetTypedCode();
        this.stillListedIn.set(stillListed ? name : null);
        this.reconnected.set(false);
        this.reread();
      },
      (_key, error) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) {
          this.errorKey.set(null);
          this.forgetTypedCode();
          this.reread();
        }
      },
    );
  }

  protected steppedUp(): void {
    this.followsFocus = true;
    this.stepUp.close();
    const again = this.again;
    if (again !== null) {
      again();
      return;
    }
    const code = this.heldCode();
    if (code === null) {
      this.errorKey.set(APP_LINK_STEP_UP_DONE_KEY);
      this.keepFocus();
      return;
    }
    this.errorKey.set(null);
    this.sendConnect(code);
  }

  private keepFocus(): void {
    if (!this.followsFocus) return;
    afterNextRender(
      () => {
        const active = document.activeElement;
        if (active !== null && active !== document.body) return;
        FOCUS_ORDER.map((selector) => this.root.querySelector<HTMLElement>(selector)).find((element) => element !== null)?.focus();
      },
      { injector: this.injector },
    );
  }

  private forgetTypedCode(): void {
    const input = this.root.querySelector<HTMLInputElement>('#kc-app-link-code-input');
    if (input !== null) input.value = '';
    this.codeTyped.set(false);
  }

  private dropCode(): void {
    this.heldCode.set(null);
  }

  private checkOnOpen(): void {
    this.check(true, () => {
      if (this.view() === 'preview') this.loadPreview();
    });
  }

  private check(background = false, afterwards: () => void = () => undefined): void {
    this.run(
      this.api.refresh(background),
      (status) => {
        this.accept(status);
        this.page?.load();
        afterwards();
      },
      () => afterwards(),
    );
  }

  private reread(): void {
    this.run(this.api.status(), (status) => {
      this.accept(status);
      this.page?.load();
    });
  }

  private accept(status: AppLinkStatus): void {
    this.status.set(status);
    this.linkedPicture.accept(status);
    if (status.state !== 'Preview') this.preview.set(null);
    const name = status.sourceName;
    this.page?.setManagedSource(status.state === 'Active' && name !== null ? { name, address: status.sourceAddress } : null);
  }

  private run<TValue>(
    call: Observable<TValue>,
    next: (value: TValue) => void,
    failed: (key: string | null, error: unknown) => void = () => undefined,
    noRepeat: () => void = () => undefined,
  ): void {
    this.busy.set(true);
    this.again = null;
    let after: () => void = () => undefined;
    call
      .pipe(
        finalize(() => {
          this.busy.set(false);
          after();
          this.keepFocus();
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (value) => (after = () => next(value)),
        error: (error: unknown) => {
          const handled = this.handledByApp(error);
          const key = handled ? null : appLinkErrorKey(error);
          this.errorKey.set(key);
          if (handled) noRepeat();
          else this.stepUp.offer(error, noRepeat);
          after = () => failed(key, error);
        },
      });
  }
}
