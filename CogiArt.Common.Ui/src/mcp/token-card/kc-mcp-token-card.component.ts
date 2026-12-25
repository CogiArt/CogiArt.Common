// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Zugriff für KI-Werkzeuge" of the settings page (kc-mcp-token-card): the owner manages the access tokens with which an
 * external AI tool reaches the app's MCP endpoint. A label (required, at most 60 characters) and, only when the API offers scopes,
 * a scope (the default scope first) create a token; the token is shown once in a read-only field with a copy button and a warning
 * that it is not shown again, and the dismiss button removes it from memory (it lives only in the signal createdToken, never in a
 * storage or a log). The list shows label, the start and the last four characters of each token, scope (if scopes exist), created,
 * expires, last used (or "never used") and the state; an active token can be revoked after a question (destructive confirm
 * dialog via KC_DIALOG_OPENER), then the list is reloaded. A hint tells the limit of active tokens and the lifetime. Two copyable
 * connection examples (a JSON block and a command line) are built from the public address (KC_MCP_PUBLIC_BASE_URL, else the address of
 * the page), the route and the server name, with the placeholder in place of a token; when that address is plain http to another
 * machine a warning says that the token would travel unencrypted (insecureAddress). A refusal is shown at its field or above the
 * list; a success of a revoke goes to KC_NOTIFIER.success when the app offers one. There is no form: Enter in the label field creates.
 * The card provides the page service. A scope is shown by the app's word for it (key mcp-settings.scope-name.<scope>, optional; without it
 * the scope itself). Under the shown token a hint says that a copied token may stay in the clipboard history of the system. A scope the
 * API lists in confirmScopes shows a warning and a checkbox that must be ticked before the token is created (the API refuses it
 * otherwise); such tokens carry a warning icon in the list. When the API counts calls (callCountWindowDays), each token shows its count.
 * @param access - Emits what stays visible when a page folds the card: how many tokens are active (and of another scope than the default one),
 * whether the list could not be read, and whether the address is unencrypted
 * @param showSnippets - False leaves out the library's connection examples (for an app with its own guide); the plain-http warning stays
 * @param label - The text of the field "Name"
 * @param scopeChoice - The scope the owner picked; null while the default is still in force
 * @param createdToken - The token just created, with its secret; null when none is shown
 * @param copied - What was copied last ("token", "json" or "cli"), shown as a check mark for a moment; null when nothing
 * @param busy - A write is running or its question is open
 * @param labelErrorKey - i18n key of the refusal of the label; null when there is none
 * @param scopeErrorKey - i18n key of the refusal of the scope; null when there is none
 * @param scopeConfirmed - The owner ticked the confirmation of the chosen scope (only asked for a scope of confirmScopes, reset when
 * the scope changes or a token was created)
 * @param errorKey - i18n key of a refusal that concerns the whole card; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, Injector, input, OnInit, output, signal, ElementRef, untracked } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KcKeptCall } from '../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KC_NOTIFIER, KcIconCommandDirective, KcTimestampPipe } from '../../core';
import { KcExplanationComponent } from '../../core/explanation';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { LanguageService } from '../../language';
import { copyToClipboard } from '../shared/copy-to-clipboard.helper';
import { CreatedMcpToken } from '../shared/created-mcp-token.interface';
import { McpErrorKeys } from '../shared/mcp-error-keys.constants';
import { McpLimits } from '../shared/mcp-limits.constants';
import { isPlainHttpToAnotherMachine } from '../shared/mcp-public-address.helper';
import { mcpCliSnippet, mcpJsonSnippet, MCP_TOKEN_PLACEHOLDER } from '../shared/mcp-connection-snippets.helper';
import { McpTokenAccess } from '../shared/mcp-token-access.interface';
import { McpTokenState } from '../shared/mcp-token-state.type';
import { McpToken } from '../shared/mcp-token.interface';
import { KC_MCP_PUBLIC_BASE_URL } from '../shared/mcp-tokens';
import { McpWriteResult } from '../shared/mcp-write-result.interface';
import { MCP_ICONS } from './mcp-icons.constants';
import { McpTokenPageService } from './mcp-token-page.service';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

type CopyTarget = 'token' | 'json' | 'cli';

const STATE_KEYS: Readonly<Record<McpTokenState, string>> = {
  Active: 'mcp-settings.state.active',
  Expired: 'mcp-settings.state.expired',
  Revoked: 'mcp-settings.state.revoked',
};

const ACTIVE_STATE: McpTokenState = 'Active';
const COPIED_RESET_MS = 2000;
const SCOPE_NAME_KEY_PREFIX = 'mcp-settings.scope-name.';
const REVOKE_TITLE_KEY = 'mcp-settings.revoke-title';
const REVOKE_MESSAGE_KEY = 'mcp-settings.revoke-message';
const REVOKE_CONFIRM_KEY = 'mcp-settings.revoke';
const REVOKED_KEY = 'mcp-settings.revoked';
const CREATED_KEY = 'mcp-settings.created-done';

@Component({
  selector: 'kc-mcp-token-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcExplanationComponent, KcTimestampPipe, KcStepUpAgainComponent],
  providers: [McpTokenPageService],
  templateUrl: './kc-mcp-token-card.component.html',
  styleUrl: './kc-mcp-token-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpTokenCardComponent implements OnInit {
  protected readonly page = inject(McpTokenPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = MCP_ICONS;
  protected readonly labelMaxLength = McpLimits.LABEL_MAX_LENGTH;
  protected readonly tokenPlaceholder = MCP_TOKEN_PLACEHOLDER;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly publicBaseUrl = inject(KC_MCP_PUBLIC_BASE_URL);
  protected readonly insecureAddress = isPlainHttpToAnotherMachine(this.publicBaseUrl);

  readonly showSnippets = input(true);
  readonly access = output<McpTokenAccess>();

  protected readonly label = signal('');
  protected readonly scopeChoice = signal<string | null>(null);
  protected readonly createdToken = signal<CreatedMcpToken | null>(null);
  protected readonly copied = signal<CopyTarget | null>(null);
  protected readonly busy = signal(false);
  protected readonly labelErrorKey = signal<string | null>(null);
  protected readonly scopeErrorKey = signal<string | null>(null);
  protected readonly scopeConfirmed = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();

  protected readonly scopes = computed(() => this.page.settings()?.scopes ?? []);
  protected readonly scope = computed<string | null>(() => {
    if (this.scopes().length === 0) return null;
    return this.scopeChoice() ?? this.page.settings()?.defaultScope ?? this.scopes()[0];
  });
  protected readonly confirmScopes = computed(() => this.page.settings()?.confirmScopes ?? []);
  protected readonly needsConfirmation = computed(() => {
    const scope = this.scope();
    return scope !== null && this.confirmScopes().includes(scope);
  });
  protected readonly callCountWindowDays = computed(() => this.page.settings()?.callCountWindowDays ?? null);
  protected readonly jsonSnippet = computed(() => {
    const settings = this.page.settings();
    return settings === null ? null : mcpJsonSnippet(this.publicBaseUrl, settings);
  });
  protected readonly cliSnippet = computed(() => {
    const settings = this.page.settings();
    return settings === null ? null : mcpCliSnippet(this.publicBaseUrl, settings);
  });

  private copiedTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.clearCopiedTimer());
    effect(() => {
      const defaultScope = this.page.settings()?.defaultScope ?? null;
      const answered = this.page.tokensAnswered() && this.page.settings() !== null;
      const active = this.page.tokens().filter((token) => token.state === ACTIVE_STATE);
      const access: McpTokenAccess = {
        activeTokens: answered ? active.length : null,
        wideTokens: answered && defaultScope !== null ? active.filter((token) => (token.scope ?? defaultScope) !== defaultScope).length : 0,
        failed: !answered && this.page.errorKey() !== null,
        insecureAddress: this.insecureAddress,
      };
      untracked(() => this.access.emit(access));
    });
    kcReportUnsavedInput({ input: () => this.label().trim() !== '' || this.scopeConfirmed(), once: () => this.createdToken() !== null });
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected create(): void {
    if (this.busy() || this.createdToken() !== null) return;
    const label = this.label().trim();
    this.clearErrors();
    if (label === '') {
      this.labelErrorKey.set(McpErrorKeys.LABEL_MISSING);
      return;
    }
    if (this.needsConfirmation() && !this.scopeConfirmed()) {
      this.errorKey.set(McpErrorKeys.CONFIRMATION);
      return;
    }
    this.sendCreate(label, this.scope(), this.needsConfirmation() && this.scopeConfirmed());
  }

  // Keeps the same call for after the proof the server may ask for.
  private sendCreate(label: string, scope: string | null, confirmed: boolean): void {
    this.kept.drop();
    this.send(this.page.createToken(label, scope, confirmed), (result) => {
      if (result.created === null) return;
      this.createdToken.set(result.created);
      this.focus('#kc-mcp-created-token');
      this.copied.set(null);
      this.label.set('');
      this.scopeConfirmed.set(false);
      this.notifier.success?.(CREATED_KEY);
    }, () => {
      this.errorKey.set(null);
      this.kept.keep(() => this.sendCreate(label, scope, confirmed), { key: 'auth.step-up.after.token-create', params: { name: label } });
    });
  }

  protected chooseScope(scope: string): void {
    this.scopeChoice.set(scope);
    this.scopeConfirmed.set(false);
  }

  protected isConfirmScope(scope: string | null): boolean {
    return scope !== null && this.confirmScopes().includes(scope);
  }

  protected scopeNameKey(scope: string): string {
    return SCOPE_NAME_KEY_PREFIX + scope;
  }

  protected stateKey(token: McpToken): string {
    return STATE_KEYS[token.state];
  }

  protected dismissToken(): void {
    this.createdToken.set(null);
    this.copied.set(null);
    this.focus('#kc-mcp-label');
  }

  protected copyToken(): void {
    const created = this.createdToken();
    if (created !== null) void this.copy('token', created.token);
  }

  protected copyJson(): void {
    const snippet = this.jsonSnippet();
    if (snippet !== null) void this.copy('json', snippet);
  }

  protected copyCli(): void {
    const snippet = this.cliSnippet();
    if (snippet !== null) void this.copy('cli', snippet);
  }

  protected revoke(token: McpToken): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.clearErrors();
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: REVOKE_TITLE_KEY,
          messageKey: REVOKE_MESSAGE_KEY,
          messageParams: { label: token.label },
          confirmKey: REVOKE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.focusRoot);
        this.sendRevoke(token);
      },
      () => this.busy.set(false),
    );
  }

  private sendRevoke(token: McpToken): void {
    this.send(this.page.revokeToken(token.id, token.label), () => this.notifier.success?.(REVOKED_KEY));
  }

  private send(write: Observable<McpWriteResult>, onSuccess: (result: McpWriteResult) => void, unproven?: () => void): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded || result.handledByApp === true) return;
        this.labelErrorKey.set(result.labelErrorKey);
        this.scopeErrorKey.set(result.scopeErrorKey);
        this.errorKey.set(result.errorKey);
        if (result.labelErrorKey === null && result.scopeErrorKey === null && result.errorKey === null) onSuccess(result);
        if (result.errorKey === AuthErrorKeys.FRESH_SIGN_IN) unproven?.();
      });
  }

  private async copy(target: CopyTarget, text: string): Promise<void> {
    if (!(await copyToClipboard(text))) return;
    this.copied.set(target);
    this.clearCopiedTimer();
    this.copiedTimer = setTimeout(() => this.copied.set(null), COPIED_RESET_MS);
  }

  private clearCopiedTimer(): void {
    if (this.copiedTimer !== null) clearTimeout(this.copiedTimer);
    this.copiedTimer = null;
  }

  private clearErrors(): void {
    this.labelErrorKey.set(null);
    this.scopeErrorKey.set(null);
    this.errorKey.set(null);
  }

  private focus(selector: string): void {
    focusAfterRender(this.injector, this.focusRoot, selector);
  }
}
