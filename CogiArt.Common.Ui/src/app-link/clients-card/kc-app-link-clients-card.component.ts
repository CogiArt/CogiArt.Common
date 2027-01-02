// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Connected apps" of the source app (kc-app-link-clients-card): the owner creates a one-time code, hands it to another app and
 * sees the connected apps by the names they gave. The new code lives only in the signal createdCode: it is shown in a read-only field
 * with a copy button and leaves memory on "hide", when the list shows that an app used it, after its ten minutes or with the card.
 * A connected app is disconnected only after a question that says a lost PC also needs new keys at the providers; a waiting code is
 * cancelled with a question of its own. No code can be created while the AI settings are locked or the app is itself linked.
 * An app switches the card on by placing it (its API maps the source routes of AppLink).
 * The tick for a new code names exactly the parts of the shared settings the source says it offers, and is missing when it offers none.
 * Each connection that is not revoked has one tick for the shared settings, set and taken back without a new code (setting it
 * may ask for a fresh sign-in); further rights of a connection belong below it.
 * An app listed for details only for replacing has a tick for them; inside a frame a line tells whether they are on, with a button that
 * opens the protected window.
 * Where the source offers the shared sign-in, each such connection has a second tick for it, shown only once its state was read,
 * and a new code has one that is not preselected: the right is given after the code exists, and a failure is said.
 * For an app the revocation cannot reach (revocationDeliverable false) the question and a lasting notice say that it keeps the
 * keys and that they must be replaced at the providers.
 * A creation refused for a missing fresh sign-in shows the step-up form of the library. Of several connected apps with one name,
 * the older ones ask to be disconnected; nothing is disconnected by itself, since the name is what the app claims.
 * @param keysKeptBy - The name of the app just disconnected that keeps its keys; null when none
 * @param createdCode - The code just created; null when none is shown
 * @param copied - The code was copied a moment ago
 * @param busy - A write is running or its question is open
 * @param errorKey - i18n key of a refusal; null when there is none
 */
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  Injector,
  input,
  OnInit,
  signal,
  untracked,
  ElementRef,
} from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { catchError, finalize, forkJoin, map, Observable, of, Subscription, tap } from 'rxjs';
import { HttpStatus, injectErrorHandledByApp, KC_NOTIFIER, KcIconCommandDirective, KcTimestampPipe, LoadedResource, statusOf } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { LanguageService } from '../../language';
import { copyToClipboard } from '../../mcp/shared/copy-to-clipboard.helper';
import { ABOUT_ME_LOOKS } from '../about-me-card/kc-about-me-card.constants';
import { AppLinkClientList } from '../shared/app-link-client-list.interface';
import { AppLinkClient } from '../shared/app-link-client.interface';
import { AppLinkClientState } from '../shared/app-link-client-state.type';
import { AppLinkCodeCreated } from '../shared/app-link-code-created.interface';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import { APP_LINK_CLIENT_GONE_KEY } from '../shared/app-link-error-keys.constants';
import { appLinkPartKey } from '../shared/app-link-part-key.helper';
import { appLinkRightKey } from '../shared/app-link-right-keys.constants';
import { APP_LINK_ICONS } from '../shared/app-link-icons.constants';
import { APP_LINK_BASE_SECTIONS, APP_LINK_SPEECH_SECTION } from '../shared/app-link-routes.constants';
import { kcLlmWindowAsker } from '../../llm/shared/llm-window-asker.helper';
import { KC_LLM_SWITCH_OFF, KC_LLM_SWITCH_ON } from '../../llm/shared/llm-window-step.constants';
import { KC_APP_MASK_WINDOW_STEP, KC_APP_REVOKE_WINDOW_STEP, KC_APP_SHARE_WINDOW_STEP } from '../shared/app-link-window-step.constants';
import { DataAppLinkService } from '../shared/data-app-link.service';
import { APP_LINK_STEP_UP_DONE_KEY } from '../shared/app-link-step-up.constants';
import { AppLinkStepUpService } from '../shared/app-link-step-up.service';
import { KcStepUpFormComponent } from '../../auth/step-up/kc-step-up-form.component';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const CODE_SHOWN_MS = 10 * 60 * 1000;
const COPIED_RESET_MS = 2000;
const REVOKED_KEY = 'app-link.clients.revoked';
const SIGN_IN_FAILED_KEY = 'app-link.clients.sign-in-failed';

const REVOKE_DIALOG = { titleKey: 'app-link.clients.revoke-title', confirmKey: 'app-link.clients.revoke' };
const REVOKE_MESSAGE_KEY = 'app-link.clients.revoke-message';
const UNDELIVERABLE_MESSAGE_KEY = 'app-link.clients.revoke-undeliverable-message';
const CANCEL_CODE_DIALOG = {
  titleKey: 'app-link.clients.cancel-code-title',
  messageKey: 'app-link.clients.cancel-code-message',
  confirmKey: 'app-link.clients.cancel-code',
};

const STATE_KEYS: Readonly<Record<AppLinkClientState, string>> = {
  Waiting: 'app-link.clients.state.waiting',
  Active: 'app-link.clients.state.active',
  Revoked: 'app-link.clients.state.revoked',
};

@Component({
  selector: 'kc-app-link-clients-card',
  host: { 'data-kc-shown': 'conduct/settings-apps' },
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcTimestampPipe, KcStepUpFormComponent],
  providers: [AppLinkStepUpService],
  templateUrl: './kc-app-link-clients-card.component.html',
  styleUrl: './kc-app-link-clients-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcAppLinkClientsCardComponent implements OnInit {
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly api = inject(DataAppLinkService);
  /** Inside a frame access is not handed out or taken: the card shows it and leads to the own page. */
  readonly windowAt = input<string | null>(null);
  protected readonly framed = computed(() => this.windowAt() !== null);
  private readonly ask = kcLlmWindowAsker(inject<ElementRef<HTMLElement>>(ElementRef).nativeElement);
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();
  protected readonly language = inject(LanguageService).language;
  private readonly translate = inject(TranslateService);
  protected readonly icons = APP_LINK_ICONS;
  protected readonly stepUp = inject(AppLinkStepUpService);

  private readonly clientList = new LoadedResource<AppLinkClientList | null>(() => this.api.clients(), null, this.destroyRef);
  protected readonly list = this.clientList.value;
  protected readonly loading = this.clientList.loading;
  protected readonly loadErrorKey = this.clientList.errorKey;

  protected readonly createdCode = signal<AppLinkCodeCreated | null>(null);
  protected readonly copied = signal(false);
  protected readonly busy = signal(false);
  private readonly creating = signal(false);
  protected readonly sharesSettings = signal(true);
  protected readonly sharesSignIn = signal(false);
  /** Which app the next code is for; empty when the owner names none. */
  protected readonly appKind = signal('');
  protected readonly appName = computed(() => this.list()?.appChoices?.find((choice) => choice.kind === this.appKind())?.name ?? '');
  protected readonly signIns = signal<ReadonlyMap<string, boolean>>(new Map());
  protected readonly errorKey = signal<string | null>(null);
  protected readonly keysKeptBy = signal<string | null>(null);
  protected readonly canCreate = computed(() => {
    const list = this.list();
    return list !== null && !list.locked && !list.linked && !this.busy();
  });

  protected readonly offered = computed(() => this.list()?.offeredSharedSections ?? []);

  protected readonly offersSpeech = computed(() => this.offered().includes(APP_LINK_SPEECH_SECTION));
  protected readonly partKey = appLinkPartKey;

  protected readonly olderDuplicates = computed(() => {
    const active = (this.list()?.clients ?? []).filter((client) => client.state === 'Active');
    const newestFirst = [...active].sort((left, right) => Date.parse(right.createdUtc) - Date.parse(left.createdUtc));
    const names = new Set<string>();
    const older = new Set<string>();
    for (const client of newestFirst) {
      const name = client.label.trim().toLowerCase();
      if (name !== '' && names.has(name)) older.add(client.id);
      names.add(name);
    }
    return older;
  });

  private codeTimer: ReturnType<typeof setTimeout> | null = null;
  private copiedTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    kcReportUnsavedInput({ once: () => this.createdCode() !== null || this.creating() });
    effect(() => {
      const list = this.list();
      const created = untracked(() => this.createdCode());
      if (list !== null && created !== null && !list.clients.some((client) => client.id === created.id && client.state === 'Waiting')) {
        untracked(() => this.forgetCode());
      }
    });
    effect((onCleanup) => {
      const list = this.list();
      if (list === null) return;
      const read = untracked(() => this.readSignIns(list));
      onCleanup(() => read?.unsubscribe());
    });
    this.destroyRef.onDestroy(() => {
      this.forgetCode();
      this.clearCopiedTimer();
    });
  }

  ngOnInit(): void {
    this.clientList.load();
  }

  protected reload(): void {
    this.errorKey.set(null);
    this.clientList.load();
  }

  protected create(): void {
    if (!this.canCreate()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.stepUp.close();
    this.forgetCode();
    this.creating.set(true);
    const wantsSignIn = this.list()?.offersSignIn === true && this.sharesSignIn();
    // With the own proof the right goes with the code; otherwise it is given once the code exists.
    const withSignIn = wantsSignIn && this.list()?.ownProof !== true;
    this.api
      .createCode(
        [...APP_LINK_BASE_SECTIONS, ...(this.sharesSettings() ? (this.list()?.offeredSharedSections ?? []) : [])],
        wantsSignIn && !withSignIn,
        this.appKind(),
        this.appName(),
      )
      .pipe(tap(() => this.appKind.set('')))
      .pipe(
        finalize(() => this.creating.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (created) => {
          this.createdCode.set(created);
          this.sharesSignIn.set(false);
          this.focus('#kc-app-link-code');
          this.codeTimer = setTimeout(() => this.forgetCode(), CODE_SHOWN_MS);
          if (withSignIn) {
            this.giveSignIn(created.id);
          } else {
            this.busy.set(false);
            this.clientList.load();
          }
        },
        error: (error: unknown) => {
          this.busy.set(false);
          this.showFailure(error);
          this.clientList.load();
        },
      });
  }

  protected forgetCode(): void {
    if (this.codeTimer !== null) clearTimeout(this.codeTimer);
    this.codeTimer = null;
    this.createdCode.set(null);
    this.copied.set(false);
  }

  protected dismissCode(): void {
    this.forgetCode();
    this.focus('#kc-app-link-create');
  }

  protected copyCode(): void {
    const created = this.createdCode();
    if (created === null) return;
    void copyToClipboard(created.code).then((done) => {
      if (!done || this.createdCode() !== created) return;
      this.copied.set(true);
      this.clearCopiedTimer();
      this.copiedTimer = setTimeout(() => this.copied.set(false), COPIED_RESET_MS);
    });
  }

  protected stateKey(client: AppLinkClient): string {
    return STATE_KEYS[client.state];
  }

  protected readonly rightKey = appLinkRightKey;

  protected sharesAll(client: AppLinkClient): boolean {
    return this.offered().every((section) => client.sharedSections.includes(section));
  }

  protected sharesSome(client: AppLinkClient): boolean {
    return !this.sharesAll(client) && client.sharedSections.length > 0;
  }

  protected share(client: AppLinkClient, box: HTMLInputElement): void {
    const at = this.windowAt();
    // Inside a frame only giving is offered, in the protected window with the proof; the tick shows what the server has.
    if (at !== null) {
      box.checked = this.sharesAll(client);
      this.ask(at, KC_APP_SHARE_WINDOW_STEP, client.id, () => this.clientList.load());
      return;
    }
    if (this.busy()) {
      box.checked = !box.checked;
      return;
    }
    const wanted = box.checked;
    this.busy.set(true);
    this.errorKey.set(null);
    this.stepUp.close();
    (wanted ? this.api.shareSettings(client.id, client.label) : this.api.stopSharingSettings(client.id))
      .pipe(finalize(() => this.busy.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.clientList.load(),
        error: (error: unknown) => {
          box.checked = !wanted;
          box.indeterminate = this.sharesSome(client);
          if (statusOf(error) === HttpStatus.NOT_FOUND) {
            this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
          } else {
            this.showFailure(error);
          }
          this.clientList.load();
        },
      });
  }

  protected changeSignIn(client: AppLinkClient, box: HTMLInputElement): void {
    this.changeRight(client, box, (wanted) => this.api.setSignIn(client.id, wanted, client.label));
  }

  protected changeMasking(client: AppLinkClient, box: HTMLInputElement): void {
    const shown = ABOUT_ME_LOOKS.map((look) => look.key).filter((key) => client.maskKinds?.includes(key));
    this.changeRight(client, box, (wanted) =>
      this.api.setMasking(client.id, wanted, wanted ? shown : shown.filter((kind) => !client.unconfirmedMaskKinds?.includes(kind)), client.label),
    );
  }

  /** Inside a frame the row only tells the state; the change is made in the protected window. */
  protected askMasking(client: AppLinkClient, allow: boolean): void {
    const at = this.windowAt();
    if (at !== null) this.ask(at, KC_APP_MASK_WINDOW_STEP, (allow ? KC_LLM_SWITCH_ON : KC_LLM_SWITCH_OFF) + client.id, () => this.clientList.load());
  }

  /** The details an app can get only to replace them, as the card «About me» names them. */
  protected maskFields(client: AppLinkClient): string {
    return this.fieldNames((client.maskKinds ?? []).filter((kind) => !client.unconfirmedMaskKinds?.includes(kind)));
  }

  protected fieldNames(kinds: readonly string[]): string {
    const labels = ABOUT_ME_LOOKS.filter((look) => kinds.includes(look.key)).map((look) => this.translate.instant(look.labelKey) as string);
    return new Intl.ListFormat(this.language(), { type: 'conjunction' }).format(labels);
  }

  private changeRight(client: AppLinkClient, box: HTMLInputElement, change: (wanted: boolean) => Observable<void>): void {
    if (this.busy()) {
      box.checked = !box.checked;
      return;
    }
    const wanted = box.checked;
    this.busy.set(true);
    this.errorKey.set(null);
    this.stepUp.close();
    change(wanted)
      .pipe(finalize(() => this.busy.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.clientList.load(),
        error: (error: unknown) => {
          box.checked = !wanted;
          if (statusOf(error) === HttpStatus.NOT_FOUND) {
            this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
          } else {
            this.showFailure(error);
          }
          this.clientList.load();
        },
      });
  }

  private giveSignIn(clientId: string): void {
    this.api
      .setSignIn(clientId, true)
      .pipe(finalize(() => this.busy.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.clientList.load(),
        error: (error: unknown) => {
          this.showFailure(error);
          this.errorKey.set(SIGN_IN_FAILED_KEY);
          this.clientList.load();
        },
      });
  }

  private readSignIns(list: AppLinkClientList): Subscription | null {
    const open = list.offersSignIn ? list.clients.filter((client) => client.state !== 'Revoked') : [];
    if (open.length === 0) {
      this.signIns.set(new Map());
      return null;
    }
    const reads = open.map((client) =>
      this.api.signIn(client.id).pipe(
        catchError(() => of(null)),
        map((allowed) => [client.id, allowed] as const),
      ),
    );
    return forkJoin(reads).subscribe((answers) =>
      this.signIns.set(new Map(answers.filter((answer): answer is readonly [string, boolean] => answer[1] !== null))),
    );
  }

  protected revoke(client: AppLinkClient): void {
    const at = this.windowAt();
    // Inside a frame the app is disconnected in the protected window, with the proof.
    if (at !== null) return this.ask(at, KC_APP_REVOKE_WINDOW_STEP, client.id, () => this.clientList.load());
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.keysKeptBy.set(null);
    const waiting = client.state === 'Waiting';
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure(
          waiting
            ? { ...CANCEL_CODE_DIALOG, messageParams: {} }
            : {
                ...REVOKE_DIALOG,
                messageKey: client.revocationDeliverable ? REVOKE_MESSAGE_KEY : UNDELIVERABLE_MESSAGE_KEY,
                messageParams: { name: client.label },
              },
        ),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.focusRoot);
        this.send(client);
      },
      () => this.busy.set(false),
    );
  }

  private send(client: AppLinkClient): void {
    this.api
      .revoke(client.id, client.label)
      .pipe(finalize(() => this.busy.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          if (this.createdCode()?.id === client.id) this.forgetCode();
          if (client.state !== 'Waiting') {
            this.notifier.success?.(REVOKED_KEY);
            if (!client.revocationDeliverable) this.keysKeptBy.set(client.label);
          }
          this.clientList.load();
        },
        error: (error: unknown) => {
          if (statusOf(error) === HttpStatus.NOT_FOUND) {
            this.errorKey.set(APP_LINK_CLIENT_GONE_KEY);
          } else {
            this.showFailure(error);
          }
          this.clientList.load();
        },
      });
  }

  protected steppedUp(): void {
    this.stepUp.close();
    this.errorKey.set(APP_LINK_STEP_UP_DONE_KEY);
    this.focus('#kc-app-link-create');
  }

  private showFailure(error: unknown): void {
    if (this.handledByApp(error)) return;
    this.errorKey.set(appLinkErrorKey(error));
    this.stepUp.offer(error);
  }

  private clearCopiedTimer(): void {
    if (this.copiedTimer !== null) clearTimeout(this.copiedTimer);
    this.copiedTimer = null;
  }

  private focus(selector: string): void {
    focusAfterRender(this.injector, this.focusRoot, selector);
  }
}
