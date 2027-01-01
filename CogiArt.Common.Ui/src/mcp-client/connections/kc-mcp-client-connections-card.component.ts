// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Connected apps" (kc-mcp-client-connections-card): the owner connects the tool servers of other apps, so the app's assistant can
 * use their tools. The intro and the data-flow notice are the app's texts; folded with the intro stand the notice and the line that
 * names the allowed https hosts, the call deadline, the calls per run and the most connections. Each connection shows unfolded its
 * name, the status of the last check, after a check what the token may do in words (a right the card does not know stays as the other
 * app sends it), the tool counts without the zeros, a marker when tools are new or changed, whether it is switched off, a notice when
 * the token has expired, ends soon or is no longer renewed (mcpClientTokenNotice) and a warning when another program answers (every
 * tool is off then). Folded under "Details": the key, the address, the token only as "…" and its last characters with its end ("not
 * known" without one), for a connection a setup made its last renewal, the time of the last check, the server seen then next to the
 * one the owner accepted tools from, and the rights as the other app names them. The actions sit in their own row below the text: test
 * and show the tools (kc-mcp-client-tools-panel) as icon buttons, and in the actions menu (kc-mcp-client-actions-menu) refresh the
 * tools, switch on or off, rename inline (the field takes the focus; Enter or the check saves, Escape or the cross cancels), replace
 * the token, change the address (with a new token) and delete after a question (KC_DIALOG_OPENER). "Add a connection" opens
 * kc-mcp-client-add-panel; after a successful add the tools of that connection are opened so the owner chooses what may be done. A refusal is
 * shown above the list; after a refusal of the recovery restriction every write is disabled. The card provides the page service.
 * @param adding - True while the add panel is open
 * @param justAddedId - The connection just added, whose tools panel asks the owner to choose; null otherwise
 * @param editingId - The connection whose name is being edited; null when none
 * @param editName - The text of the inline name field
 * @param credentials - The open credentials form (connection and mode); null when none
 * @param lastCheck - The connection and answer of the last test or refresh; null when none
 * @param busy - A write is running or its question is open
 * @param checking - That write is a test or refresh: its command only says that it is unavailable, so it keeps the focus
 * @param errorKey - i18n key of a refusal; null when there is none
 * A switch that needs a fresh proof shows the step before a sensitive change and is sent again once it is given.
 */
import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, OnInit, signal, viewChild, effect, input, untracked } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { COMMON_SAVED_KEY, KC_NOTIFIER, KcIconCommandDirective, KcTimestampPipe } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { KcExplanationComponent } from '../../core/explanation';
import { LanguageService } from '../../language';
import { KcMcpClientAddPanelComponent } from '../add-panel/kc-mcp-client-add-panel.component';
import { KcMcpClientCredentialsFormComponent } from '../credentials/kc-mcp-client-credentials-form.component';
import { KcMcpClientActionsMenuComponent } from '../menu/kc-mcp-client-actions-menu.component';
import { McpClientMenuItem } from '../menu/mcp-client-menu-item.interface';
import { McpClientToolCountText } from './mcp-client-tool-count-text.interface';
import { mcpClientScopeKey } from '../shared/mcp-client-scope-key.helper';
import { mcpClientToolCountTexts } from './mcp-client-tool-count-texts.helper';
import { McpClientCheckResult } from '../shared/mcp-client-check-result.interface';
import { KcAfterProof } from '../../auth/step-up/kc-after-proof.interface';
import { KcKeptCall } from '../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { McpClientErrorKeys } from '../shared/mcp-client-error-keys.constants';
import { McpClientConnectionStatus } from '../shared/mcp-client-connection-status.type';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientLimits } from '../shared/mcp-client-limits.constants';
import { McpClientTokenNotice, mcpClientTokenNotice } from '../shared/mcp-client-token-notice.helper';
import { MCP_CLIENT_OTHER_STATUS_KEY, MCP_CLIENT_STATUS_KEYS } from '../shared/mcp-client-text-keys.constants';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';
import { KcMcpClientToolsPanelComponent } from '../tools-panel/kc-mcp-client-tools-panel.component';
import { McpClientCheckAnswer } from './mcp-client-check-answer.interface';
import { MCP_CLIENT_CONNECTION_ACTIONS } from './mcp-client-connection-actions.constants';
import { McpClientCredentialEdit } from './mcp-client-credential-edit.interface';
import { MCP_CLIENT_ICONS } from './mcp-client-icons.constants';
import { keepCommandPlace } from './keep-command-place.helper';
import { McpClientPageService } from './mcp-client-page.service';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const DELETE_TITLE_KEY = 'mcp-client.delete-title';
const DELETE_MESSAGE_KEY = 'mcp-client.delete-message';
const DELETE_CONFIRM_KEY = 'mcp-client.delete';
const DELETED_KEY = 'mcp-client.deleted';
const ADDED_KEY = 'mcp-client.added';
const HOSTS_SEPARATOR = ', ';
const SERVER_SEPARATOR = ' ';
const SCOPE_SEPARATOR = ', ';
const MENU_ID_PREFIX = 'kc-mcp-client-menu-';
const MENU_LABEL_KEYS = {
  refresh: 'mcp-client.refresh-label',
  switchOff: 'mcp-client.switch-off',
  switchOn: 'mcp-client.switch-on',
  rename: 'mcp-client.rename-label',
  secret: 'mcp-client.replace-secret-label',
  address: 'mcp-client.change-address-label',
  remove: 'mcp-client.delete-label',
} as const;

@Component({
  selector: 'kc-mcp-client-connections-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [
    TranslateModule,
    FaIconComponent,
    KcIconCommandDirective,
    KcExplanationComponent,
    KcTimestampPipe,
    KcMcpClientAddPanelComponent,
    KcStepUpAgainComponent,
    KcMcpClientCredentialsFormComponent,
    KcMcpClientToolsPanelComponent,
    KcMcpClientActionsMenuComponent,
  ],
  providers: [McpClientPageService],
  templateUrl: './kc-mcp-client-connections-card.component.html',
  styleUrl: './kc-mcp-client-connections-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientConnectionsCardComponent implements OnInit {
  /** A connection whose tools open by themselves once the list is read, for a way that leads straight to them; null opens none. */
  readonly reveal = input<string | null>(null);
  private revealed: string | null = null;
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly page = inject(McpClientPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly nameMaxLength = McpClientLimits.NAME_MAX_LENGTH;
  protected readonly menuIdPrefix = MENU_ID_PREFIX;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly renameInput = viewChild<ElementRef<HTMLInputElement>>('renameInput');

  protected readonly adding = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editName = signal('');
  protected readonly credentials = signal<McpClientCredentialEdit | null>(null);
  protected readonly lastCheck = signal<{ readonly connectionId: string; readonly check: McpClientCheckResult } | null>(null);
  protected readonly busy = signal(false);
  protected readonly checking = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();
  protected readonly justAddedId = signal<string | null>(null);

  constructor() {
    effect(() => this.revealWanted());
    kcReportUnsavedInput({ input: () => this.renameChanged() });
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected plainHttp(baseUrl: string): boolean {
    return baseUrl.toLowerCase().startsWith('http:');
  }

  protected hosts(hostNames: readonly string[]): string {
    return hostNames.join(HOSTS_SEPARATOR);
  }

  protected server(name: string | null, version: string | null): string | null {
    if (name === null) return null;
    return version === null ? name : name + SERVER_SEPARATOR + version;
  }

  protected statusKey(status: McpClientConnectionStatus): string {
    return MCP_CLIENT_STATUS_KEYS[status] ?? MCP_CLIENT_OTHER_STATUS_KEY;
  }

  protected tokenNotice(connection: McpClientConnection): McpClientTokenNotice | null {
    return mcpClientTokenNotice(connection, Date.now());
  }

  protected scopeKey(scope: string): string | null {
    return mcpClientScopeKey(scope);
  }

  protected toolCounts(connection: McpClientConnection): readonly McpClientToolCountText[] {
    return mcpClientToolCountTexts(connection.toolCounts);
  }

  protected scopeList(scopes: readonly string[]): string {
    return scopes.join(SCOPE_SEPARATOR);
  }

  protected needsReview(connection: McpClientConnection): boolean {
    return connection.toolCounts.new + connection.toolCounts.changed > 0;
  }

  protected menuItems(connection: McpClientConnection): readonly McpClientMenuItem[] {
    const disabled = this.busy() || this.page.restricted();
    const labelParams = {};
    const item = (action: string, labelKey: string, icon: McpClientMenuItem['icon'], className: string, danger = false): McpClientMenuItem => ({
      action,
      labelKey,
      labelParams,
      icon,
      disabled,
      danger,
      className,
    });
    return [
      item(MCP_CLIENT_CONNECTION_ACTIONS.refresh, MENU_LABEL_KEYS.refresh, this.icons.refresh, 'connection-refresh'),
      item(
        MCP_CLIENT_CONNECTION_ACTIONS.toggle,
        connection.enabled ? MENU_LABEL_KEYS.switchOff : MENU_LABEL_KEYS.switchOn,
        this.icons.toggle,
        'connection-toggle',
      ),
      item(MCP_CLIENT_CONNECTION_ACTIONS.rename, MENU_LABEL_KEYS.rename, this.icons.rename, 'connection-rename'),
      item(MCP_CLIENT_CONNECTION_ACTIONS.secret, MENU_LABEL_KEYS.secret, this.icons.secret, 'connection-replace-secret'),
      item(MCP_CLIENT_CONNECTION_ACTIONS.address, MENU_LABEL_KEYS.address, this.icons.address, 'connection-change-address'),
      item(MCP_CLIENT_CONNECTION_ACTIONS.remove, MENU_LABEL_KEYS.remove, this.icons.remove, 'connection-delete', true),
    ];
  }

  protected run(connection: McpClientConnection, action: string): void {
    switch (action) {
      case MCP_CLIENT_CONNECTION_ACTIONS.refresh:
        this.refresh(connection);
        break;
      case MCP_CLIENT_CONNECTION_ACTIONS.toggle:
        this.toggleEnabled(connection);
        break;
      case MCP_CLIENT_CONNECTION_ACTIONS.rename:
        if (this.editingId() === connection.id) this.saveRename(connection);
        else this.startRename(connection);
        break;
      case MCP_CLIENT_CONNECTION_ACTIONS.secret:
        this.openCredentials(connection, 'secret');
        break;
      case MCP_CLIENT_CONNECTION_ACTIONS.address:
        this.openCredentials(connection, 'address');
        break;
      case MCP_CLIENT_CONNECTION_ACTIONS.remove:
        this.remove(connection);
        break;
    }
  }

  protected openAdd(): void {
    this.errorKey.set(null);
    this.adding.set(true);
  }

  protected onAdded(connectionId: string | null): void {
    this.closeAdd();
    this.notifier.success?.(ADDED_KEY);
    this.justAddedId.set(connectionId);
    if (connectionId !== null) this.page.openTools(connectionId);
  }

  protected closeAdd(): void {
    this.adding.set(false);
    this.focus('#kc-mcp-client-add');
  }

  protected closeCredentials(): void {
    const open = this.credentials();
    this.credentials.set(null);
    if (open !== null) this.focusMenu(open.connectionId);
  }

  private focusMenu(connectionId: string): void {
    this.focus(`[data-connection="${connectionId}"] .actions-menu-trigger`);
  }

  protected openCredentials(connection: McpClientConnection, mode: McpClientCredentialEdit['mode']): void {
    this.errorKey.set(null);
    this.credentials.set({ connectionId: connection.id, mode });
  }

  protected onCredentialsSaved(): void {
    this.closeCredentials();
    this.notifier.success?.(COMMON_SAVED_KEY);
  }

  private revealWanted(): void {
    const wanted = this.reveal();
    if (wanted === null || wanted === this.revealed || !this.page.connections().some((connection) => connection.id === wanted)) return;
    this.revealed = wanted;
    untracked(() => this.page.openTools(wanted));
    afterNextRender(() => this.focusRoot.querySelector(`[data-connection="${wanted}"]`)?.scrollIntoView?.(), { injector: this.injector });
  }

  protected toggleTools(connection: McpClientConnection, event: Event): void {
    keepCommandPlace(event.currentTarget as HTMLElement, this.injector);
    this.justAddedId.set(null);
    this.page.openTools(this.page.toolsFor() === connection.id ? null : connection.id);
  }

  protected toggleEnabled(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.switchConnection(
      () => this.toggleEnabled(connection),
      () => this.page.update(connection, connection.name, !connection.enabled),
      { key: connection.enabled ? 'auth.step-up.after.connection-off' : 'auth.step-up.after.connection-on', params: { name: connection.name } },
    );
  }

  protected setOutside(connection: McpClientConnection, box: HTMLInputElement): void {
    const wanted = box.checked;
    // The box shows what is stored; it moves when the list comes back.
    box.checked = connection.reachesOutside;
    this.switchOutside(connection, wanted);
  }

  private switchOutside(connection: McpClientConnection, wanted: boolean): void {
    this.switchConnection(
      () => this.switchOutside(connection, wanted),
      () => this.page.update(connection, connection.name, connection.enabled, wanted),
      { key: wanted ? 'auth.step-up.after.connection-outside-on' : 'auth.step-up.after.connection-outside-off', params: { name: connection.name } },
    );
  }

  protected startRename(connection: McpClientConnection): void {
    this.errorKey.set(null);
    this.editingId.set(connection.id);
    this.editName.set(connection.name);
    afterNextRender(() => this.renameInput()?.nativeElement.focus(), { injector: this.injector });
  }

  protected saveRename(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.send(this.page.update(connection, this.editName(), connection.enabled), () => this.cancelRename());
  }

  private renameChanged(): boolean {
    const connection = this.page.connections().find((candidate) => candidate.id === this.editingId());
    return connection !== undefined && this.editName().trim() !== connection.name;
  }

  protected cancelRename(): void {
    const id = this.editingId();
    this.editingId.set(null);
    if (id !== null) this.focusMenu(id);
  }

  protected test(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.check(connection, this.page.test(connection.id));
  }

  protected refresh(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.check(connection, this.page.refresh(connection.id));
  }

  protected remove(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          messageKey: DELETE_MESSAGE_KEY,
          messageParams: { name: connection.name },
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => {
        focusCardHeading(this.focusRoot);
        this.send(this.page.remove(connection.id, connection.name), () => this.notifier.success?.(DELETED_KEY));
      },
      () => this.busy.set(false),
    );
  }

  private check(connection: McpClientConnection, call: Observable<McpClientCheckAnswer>): void {
    this.busy.set(true);
    this.checking.set(true);
    this.errorKey.set(null);
    call
      .pipe(
        finalize(() => {
          this.busy.set(false);
          this.checking.set(false);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ check, result }) => {
        if (this.refused(result) || check === null) return;
        this.lastCheck.set({ connectionId: connection.id, check });
      });
  }

  // Switching may need a fresh proof: the step is shown and the same switch sent again once it is given.
  private switchConnection(switching: () => void, write: () => Observable<McpClientWriteResult>, after: KcAfterProof): void {
    this.kept.drop();
    this.send(write(), () => undefined, () => {
      this.errorKey.set(null);
      this.kept.keep(switching, after);
    });
  }

  private send(write: Observable<McpClientWriteResult>, onSuccess: () => void, unproven?: () => void): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (!this.refused(result)) onSuccess();
        else if (result.errorKey === McpClientErrorKeys.FRESH_SIGN_IN) unproven?.();
      });
  }

  private refused(result: McpClientWriteResult): boolean {
    if (result.sessionEnded || result.handledByApp === true) return true;
    const key = result.errorKey ?? result.fieldErrorKeys.Name ?? null;
    this.errorKey.set(key);
    return key !== null;
  }

  private focus(selector: string): void {
    focusAfterRender(this.injector, this.focusRoot, selector);
  }
}
