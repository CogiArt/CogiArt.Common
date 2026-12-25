// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tools panel of one connection: every tool the other app lists, with its name (for a tool of a known app the app's own words of
 * KC_MCP_TOOL_NAME_KEYS, the technical name small beside it; else its own name in quotation marks), its state, the server's hints the
 * owner decides on as badges, the description (collapsed), under "Details" its title, the remaining hints and the input schema (for a
 * changed tool the accepted and the seen version side by side) and a three-way choice
 * Off / Confirm / Allowed. The choice always shows the effective policy, so a new or changed tool shows Off; the server's suggestion
 * stands beside it as a label, and accepting needs the owner's own pick. An accepted tool that is off for now (connection off or
 * another server answers) shows its saved setting beside the choice and can be accepted again after a server change. Allowed is
 * disabled for a tool that may write (with the reason), a gone or unusable tool can only be Off (with the reason). Save is only
 * possible after a pick, so an untouched tool never loses its stored policy. Saving sends the fingerprint of what the owner looked at;
 * when the tool changed meanwhile the list is read again and the owner is asked to look again. Everything the other app sent is shown
 * as plain text. Right after the connection was added the heading asks the owner to choose. For a known app one button allows, one request
 * per tool, the tools the program's own reading list names (never because of the server's own hints, which only limit what may be Allowed);
 * it stops at the first refusal. The button takes only new tools nobody chose anything for, none while another server answers, and their
 * names stand above it (folded when there are many), so the owner sees what the click allows. Uses the page service of the card.
 * @param connection - The connection whose tools are shown
 * @param justAdded - True right after the connection was added
 * @param choices - The owner's unsaved choice per tool id
 * @param savingId - The tool whose policy is being saved; null when none
 * @param errorKey - i18n key of the last refusal; null when there is none
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { KC_NOTIFIER, KcTimestampPipe, COMMON_SAVED_KEY } from '../../core';
import { LanguageService } from '../../language';
import { McpClientPageService } from '../connections/mcp-client-page.service';
import { KC_MCP_TOOL_NAME_KEYS } from '../shared/kc-mcp-tool-name-keys.token';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import {
  MCP_CLIENT_HINT_KEYS,
  MCP_CLIENT_OTHER_UNUSABLE_KEY,
  MCP_CLIENT_POLICY_KEYS,
  MCP_CLIENT_TOOL_STATE_KEYS,
  MCP_CLIENT_UNUSABLE_KEYS,
} from '../shared/mcp-client-text-keys.constants';
import { McpClientToolHints } from '../shared/mcp-client-tool-hints.interface';
import { McpClientToolPolicy } from '../shared/mcp-client-tool-policy.type';
import { McpClientToolState } from '../shared/mcp-client-tool-state.type';
import { McpClientTool } from '../shared/mcp-client-tool.interface';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { KcKeptCall } from '../../auth/step-up/kc-kept-call';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { McpClientErrorKeys } from '../shared/mcp-client-error-keys.constants';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';

const POLICIES: readonly McpClientToolPolicy[] = ['Off', 'Confirm', 'Allowed'];
const OFF: McpClientToolPolicy = 'Off';
const ALLOWED: McpClientToolPolicy = 'Allowed';
const ACCEPT_KEY = 'mcp-client.tools.accept';
const NEW: McpClientToolState = 'New';
const CHANGED: McpClientToolState = 'Changed';
const SAVE_KEY = 'common.save';
const JSON_INDENT = 2;
const MOST_NAMES_SHOWN_OPEN = 5;
const FOLDED_HINTS: readonly (keyof McpClientToolHints)[] = ['idempotent'];

@Component({
  selector: 'kc-mcp-client-tools-panel',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [NgTemplateOutlet, TranslateModule, KcTimestampPipe, KcStepUpAgainComponent],
  templateUrl: './kc-mcp-client-tools-panel.component.html',
  styleUrl: './kc-mcp-client-tools-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientToolsPanelComponent {
  readonly connection = input.required<McpClientConnection>();
  readonly justAdded = input(false);

  protected readonly page = inject(McpClientPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly policies = POLICIES;
  protected readonly policyKeys = MCP_CLIENT_POLICY_KEYS;
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toolNames = inject(KC_MCP_TOOL_NAME_KEYS, { optional: true });

  protected readonly choices = signal<ReadonlyMap<string, McpClientToolPolicy>>(new Map());
  protected readonly savingId = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly kept = new KcKeptCall();
  protected readonly mostNamesShownOpen = MOST_NAMES_SHOWN_OPEN;
  protected readonly readingToAllow = computed(() => {
    if (this.connection().serverChanged) return [];
    const choices = this.choices();
    return this.page
      .tools()
      .filter(
        (tool) =>
          tool.onReadingList === true &&
          tool.mayBeAllowed &&
          tool.state === NEW &&
          tool.policy === OFF &&
          (choices.get(tool.id) ?? ALLOWED) === ALLOWED,
      );
  });

  constructor() {
    kcReportUnsavedInput({ input: () => this.page.tools().some((tool) => this.canSave(tool)) });
  }

  protected stateKey(tool: McpClientTool): string {
    return MCP_CLIENT_TOOL_STATE_KEYS[tool.state] ?? tool.state;
  }

  protected hintKeys(tool: McpClientTool, folded: boolean): string[] {
    return (Object.keys(MCP_CLIENT_HINT_KEYS) as (keyof McpClientToolHints)[])
      .filter((hint) => tool.hints[hint] === true && FOLDED_HINTS.includes(hint) === folded)
      .map((hint) => MCP_CLIENT_HINT_KEYS[hint]);
  }

  protected knownNameKey(tool: McpClientTool): string | null {
    if (tool.knownApp !== true || !this.toolNames || !Object.hasOwn(this.toolNames, tool.name)) return null;
    return this.toolNames[tool.name];
  }

  protected unusableKey(tool: McpClientTool): string | null {
    if (tool.state !== 'Unusable') return null;
    return tool.unusableReason === null ? MCP_CLIENT_OTHER_UNUSABLE_KEY : (MCP_CLIENT_UNUSABLE_KEYS[tool.unusableReason] ?? MCP_CLIENT_OTHER_UNUSABLE_KEY);
  }

  protected schemaText(schema: unknown): string {
    return JSON.stringify(schema, null, JSON_INDENT) ?? '';
  }

  protected acceptable(tool: McpClientTool): boolean {
    return tool.state !== 'Gone' && tool.state !== 'Unusable';
  }

  protected pending(tool: McpClientTool): boolean {
    return tool.state === 'New' || tool.state === 'Changed' || (tool.state === 'Accepted' && this.connection().serverChanged);
  }

  protected notInEffect(tool: McpClientTool): boolean {
    return tool.state === 'Accepted' && tool.effectivePolicy !== tool.policy;
  }

  protected choice(tool: McpClientTool): McpClientToolPolicy {
    const chosen = this.choices().get(tool.id);
    if (chosen !== undefined) return chosen;
    return this.acceptable(tool) ? tool.effectivePolicy : OFF;
  }

  protected suggestion(tool: McpClientTool): McpClientToolPolicy | null {
    if (tool.state !== NEW && tool.state !== CHANGED) return null;
    return tool.suggestedPolicy === OFF ? null : tool.suggestedPolicy;
  }

  protected savedSetting(tool: McpClientTool): McpClientToolPolicy | null {
    return this.notInEffect(tool) ? tool.policy : null;
  }

  protected disabled(tool: McpClientTool, policy: McpClientToolPolicy): boolean {
    if (policy === OFF) return false;
    return !this.acceptable(tool) || (policy === ALLOWED && !tool.mayBeAllowed);
  }

  protected choose(tool: McpClientTool, policy: McpClientToolPolicy): void {
    this.choices.update((current) => new Map(current).set(tool.id, policy));
  }

  protected canSave(tool: McpClientTool): boolean {
    const picked = this.choices().get(tool.id);
    if (picked === undefined) return false;
    return picked !== tool.policy || (this.pending(tool) && picked !== OFF);
  }

  protected saveKey(tool: McpClientTool): string {
    return this.pending(tool) && this.choice(tool) !== OFF ? ACCEPT_KEY : SAVE_KEY;
  }

  protected save(tool: McpClientTool): void {
    this.savePolicy(tool, this.choice(tool));
  }

  protected allowReading(): void {
    const waiting = [...this.readingToAllow()];
    // Only what was named at the click, and of that only what still qualifies: the owner may choose something while a sign-in is asked.
    const stillQualifies = (tool: McpClientTool): boolean =>
      this.readingToAllow().some((current) => current.id === tool.id && current.seenFingerprint === tool.seenFingerprint);
    let saved = false;
    const next = (): void => {
      const tool = waiting.shift();
      if (tool !== undefined) allow(tool);
      else if (saved) this.notifier.success?.(COMMON_SAVED_KEY);
    };
    // Also the way back after a proof: the tool the server refused is looked at again.
    const allow = (tool: McpClientTool): void => {
      if (!stillQualifies(tool)) return next();
      const done = (): void => {
        saved = true;
        next();
      };
      this.savePolicy(tool, ALLOWED, done, () => allow(tool));
    };
    next();
  }

  private savePolicy(
    tool: McpClientTool,
    policy: McpClientToolPolicy,
    then?: () => void,
    afterProof: () => void = () => this.savePolicy(tool, policy, then),
  ): void {
    if (this.savingId() !== null) return;
    this.savingId.set(tool.id);
    this.errorKey.set(null);
    this.kept.drop();
    this.page
      .setPolicy(tool, policy)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        this.savingId.set(null);
        if (result.sessionEnded || result.handledByApp === true) return;
        const key = result.errorKey ?? result.fieldErrorKeys.Policy ?? null;
        this.errorKey.set(key);
        if (key === McpClientErrorKeys.FRESH_SIGN_IN) {
          this.errorKey.set(null);
          this.kept.keep(afterProof, {
            key: policy === 'Allowed' ? 'auth.step-up.after.tool-allow' : 'auth.step-up.after.tool-confirm',
            params: { name: tool.name },
          });
        }
        if (key === null || result.toolChanged) this.forget(tool);
        if (key !== null) return;
        if (then) then();
        else this.notifier.success?.(COMMON_SAVED_KEY);
      });
  }

  private forget(tool: McpClientTool): void {
    this.choices.update((current) => {
      const next = new Map(current);
      next.delete(tool.id);
      return next;
    });
  }
}
