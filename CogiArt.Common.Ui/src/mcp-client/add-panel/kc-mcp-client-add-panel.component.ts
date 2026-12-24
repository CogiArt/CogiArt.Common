// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Inline panel of the connections card that adds a connection to another app's tool server: name, key (suggested from the name until
 * the owner types one), address and token. The token is typed into a password field and its value is taken only at submit (typing only notes whether it is empty); the field is
 * cleared before the request goes out and when the panel closes, so the token never lands in a signal, the URL or a log. A refusal
 * names the refused fields; the app's optional mcp-client.app.connection-hint (where the owner finds a token in the other app) is shown
 * only when the app brings it. It reports unsaved input while a field holds text (a suggested key follows the name) or a save runs.
 * Uses the page service of the card.
 * @param added - Emits once the connection is saved
 * @param closed - Emits when the owner closes the panel
 * @param name - The text of the name field
 * @param key - The text of the key field
 * @param keyTyped - True once the owner typed a key, so the name no longer suggests one
 * @param address - The text of the address field
 * @param reachesOutside - The switch "can pass things on", on until the owner turns it off
 * @param entryFilled - True while the token field holds text; the token itself stays in the field
 */
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, output, signal, viewChild, Injector } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KcIconCommandDirective } from '../../core';
import { McpClientPageService } from '../connections/mcp-client-page.service';
import { MCP_CLIENT_ICONS } from '../connections/mcp-client-icons.constants';
import { MCP_CLIENT_OPTIONAL_APP_KEYS } from '../required-app-keys.constants';
import { McpClientLimits } from '../shared/mcp-client-limits.constants';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';
import { suggestConnectionKey } from '../shared/suggest-connection-key.helper';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { McpClientErrorKeys } from '../shared/mcp-client-error-keys.constants';
import { KC_HOUSE_START_AGAIN_KEY } from '../../house-return/kc-house-failure.helper';
import { MCP_CLIENT_WRITE_OK } from '../shared/mcp-client-write-failure.helper';

const [CONNECTION_HINT_KEY] = MCP_CLIENT_OPTIONAL_APP_KEYS;

@Component({
  selector: 'kc-mcp-client-add-panel',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcStepUpAgainComponent],
  templateUrl: './kc-mcp-client-add-panel.component.html',
  styleUrl: './kc-mcp-client-add-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientAddPanelComponent {
  readonly added = output<void>();
  readonly closed = output<void>();

  protected readonly page = inject(McpClientPageService);
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly keyMaxLength = McpClientLimits.KEY_MAX_LENGTH;
  protected readonly nameMaxLength = McpClientLimits.NAME_MAX_LENGTH;
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly secretInput = viewChild<ElementRef<HTMLInputElement>>('secretInput');

  protected readonly entryFilled = signal(false);
  protected readonly name = signal('');
  protected readonly key = signal('');
  protected readonly keyTyped = signal(false);
  protected readonly address = signal('');
  protected readonly reachesOutside = signal(true);
  protected readonly busy = signal(false);
  protected readonly result = signal<McpClientWriteResult | null>(null);
  protected readonly repeat = signal<(() => void) | null>(null);

  constructor() {
    kcReportUnsavedInput({
      input: () => this.busy() || this.entryFilled() || this.name() !== '' || this.key() !== '' || this.address() !== '' || !this.reachesOutside(),
    });
    focusAfterRender(inject(Injector), inject<ElementRef<HTMLElement>>(ElementRef).nativeElement, 'input');
  }

  protected connectionHint(): string | null {
    const text: unknown = this.translate.instant(CONNECTION_HINT_KEY);
    return typeof text === 'string' && text !== CONNECTION_HINT_KEY && text.trim() !== '' ? text : null;
  }

  protected onName(value: string): void {
    this.name.set(value);
    if (!this.keyTyped()) this.key.set(suggestConnectionKey(value));
  }

  protected onKey(value: string): void {
    this.keyTyped.set(true);
    this.key.set(value);
  }

  protected submit(): void {
    const field = this.secretInput()?.nativeElement;
    if (this.busy() || field === undefined) return;
    const secret = field.value;
    field.value = '';
    this.entryFilled.set(false);
    const [key, name, address, outside] = [this.key(), this.name(), this.address(), this.reachesOutside()];
    this.send(() => this.page.add(key, name, address, secret, outside));
  }

  // The secret stays only in the kept call, until the proof the server asks for is given or the owner gives up.
  private send(write: () => Observable<McpClientWriteResult>): void {
    this.busy.set(true);
    this.result.set(null);
    this.repeat.set(null);
    write()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded || result.handledByApp === true) return;
        this.result.set(result);
        if (result.errorKey === McpClientErrorKeys.FRESH_SIGN_IN) this.repeat.set(() => this.send(write));
        if (result.errorKey === null && Object.keys(result.fieldErrorKeys).length === 0) this.added.emit();
      });
  }

  protected proven(): void {
    const repeat = this.repeat();
    this.repeat.set(null);
    repeat?.();
  }

  protected cancelProof(): void {
    this.repeat.set(null);
    this.result.set(null);
  }

  protected lapse(): void {
    this.repeat.set(null);
    this.result.set({ ...MCP_CLIENT_WRITE_OK, errorKey: KC_HOUSE_START_AGAIN_KEY });
  }

  protected readEntry(): void {
    this.entryFilled.set((this.secretInput()?.nativeElement.value ?? '') !== '');
  }

  protected close(): void {
    const field = this.secretInput()?.nativeElement;
    if (field !== undefined) field.value = '';
    this.closed.emit();
  }
}
