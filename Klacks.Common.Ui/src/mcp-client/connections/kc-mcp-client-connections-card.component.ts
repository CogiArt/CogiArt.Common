// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Connected apps" (kc-mcp-client-connections-card): the owner connects the tool servers of other apps, so the app's assistant can
 * use their tools. The intro and the data-flow notice are the app's texts; the notice is always shown above the list. The settings line
 * names the allowed https hosts, the call deadline, the calls per run and the most connections. Each connection shows its name, key,
 * address, the token only as "…" and its last characters, the status of the last check with its time, the server seen at that check
 * next to the one the owner accepted tools from (with a warning when another program answers: every tool is off then), the tool counts
 * with a marker when tools are new or changed, and whether it is switched off. Actions: test, refresh the tools, switch on or off,
 * rename inline (Enter saves, Escape cancels), replace the token, change the address (with a new token), delete after a question
 * (KC_DIALOG_OPENER) and show the tools (kc-mcp-client-tools-panel). "Add a connection" opens kc-mcp-client-add-panel. A refusal is
 * shown above the list; after a refusal of the recovery restriction every write is disabled. The card provides the page service.
 * @param adding - True while the add panel is open
 * @param editingId - The connection whose name is being edited; null when none
 * @param editName - The text of the inline name field
 * @param credentials - The open credentials form (connection and mode); null when none
 * @param lastCheck - The connection and answer of the last test or refresh; null when none
 * @param busy - A write is running or its question is open
 * @param errorKey - i18n key of a refusal; null when there is none
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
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
import { McpClientCheckResult } from '../shared/mcp-client-check-result.interface';
import { McpClientConnectionStatus } from '../shared/mcp-client-connection-status.type';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientLimits } from '../shared/mcp-client-limits.constants';
import { MCP_CLIENT_OTHER_STATUS_KEY, MCP_CLIENT_STATUS_KEYS } from '../shared/mcp-client-text-keys.constants';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';
import { KcMcpClientToolsPanelComponent } from '../tools-panel/kc-mcp-client-tools-panel.component';
import { McpClientCheckAnswer } from './mcp-client-check-answer.interface';
import { McpClientCredentialEdit } from './mcp-client-credential-edit.interface';
import { MCP_CLIENT_ICONS } from './mcp-client-icons.constants';
import { McpClientPageService } from './mcp-client-page.service';

const DELETE_TITLE_KEY = 'mcp-client.delete-title';
const DELETE_MESSAGE_KEY = 'mcp-client.delete-message';
const DELETE_CONFIRM_KEY = 'mcp-client.delete';
const DELETED_KEY = 'mcp-client.deleted';
const ADDED_KEY = 'mcp-client.added';
const HOSTS_SEPARATOR = ', ';
const SERVER_SEPARATOR = ' ';

@Component({
  selector: 'kc-mcp-client-connections-card',
  imports: [
    TranslateModule,
    FaIconComponent,
    KcIconCommandDirective,
    KcExplanationComponent,
    KcTimestampPipe,
    KcMcpClientAddPanelComponent,
    KcMcpClientCredentialsFormComponent,
    KcMcpClientToolsPanelComponent,
  ],
  providers: [McpClientPageService],
  templateUrl: './kc-mcp-client-connections-card.component.html',
  styleUrl: './kc-mcp-client-connections-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientConnectionsCardComponent implements OnInit {
  protected readonly page = inject(McpClientPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly nameMaxLength = McpClientLimits.NAME_MAX_LENGTH;
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly adding = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editName = signal('');
  protected readonly credentials = signal<McpClientCredentialEdit | null>(null);
  protected readonly lastCheck = signal<{ readonly connectionId: string; readonly check: McpClientCheckResult } | null>(null);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.page.load();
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

  protected needsReview(connection: McpClientConnection): boolean {
    return connection.toolCounts.new + connection.toolCounts.changed > 0;
  }

  protected openAdd(): void {
    this.errorKey.set(null);
    this.adding.set(true);
  }

  protected onAdded(): void {
    this.adding.set(false);
    this.notifier.success?.(ADDED_KEY);
  }

  protected openCredentials(connection: McpClientConnection, mode: McpClientCredentialEdit['mode']): void {
    this.errorKey.set(null);
    this.credentials.set({ connectionId: connection.id, mode });
  }

  protected onCredentialsSaved(): void {
    this.credentials.set(null);
    this.notifier.success?.(COMMON_SAVED_KEY);
  }

  protected toggleTools(connection: McpClientConnection): void {
    this.page.openTools(this.page.toolsFor() === connection.id ? null : connection.id);
  }

  protected toggleEnabled(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.send(this.page.update(connection, connection.name, !connection.enabled), () => undefined);
  }

  protected startRename(connection: McpClientConnection): void {
    this.errorKey.set(null);
    this.editingId.set(connection.id);
    this.editName.set(connection.name);
  }

  protected cancelRename(): void {
    this.editingId.set(null);
  }

  protected saveRename(connection: McpClientConnection): void {
    if (this.busy()) return;
    this.send(this.page.update(connection, this.editName(), connection.enabled), () => this.editingId.set(null));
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
      () => this.send(this.page.remove(connection.id), () => this.notifier.success?.(DELETED_KEY)),
      () => this.busy.set(false),
    );
  }

  private check(connection: McpClientConnection, call: Observable<McpClientCheckAnswer>): void {
    this.busy.set(true);
    this.errorKey.set(null);
    call
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ check, result }) => {
        if (this.refused(result) || check === null) return;
        this.lastCheck.set({ connectionId: connection.id, check });
      });
  }

  private send(write: Observable<McpClientWriteResult>, onSuccess: () => void): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (!this.refused(result)) onSuccess();
      });
  }

  private refused(result: McpClientWriteResult): boolean {
    if (result.sessionEnded || result.handledByApp === true) return true;
    const key = result.errorKey ?? result.fieldErrorKeys.Name ?? null;
    this.errorKey.set(key);
    return key !== null;
  }
}
