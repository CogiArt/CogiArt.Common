// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Inline form of a connection row that replaces the connection's token, or changes its address together with a new token (the API
 * forgets every accepted tool then, the form warns about it). The token is typed into a password field and its value is taken only at
 * submit (typing only notes whether it is empty); the field is cleared before the request goes out and when the form closes. A refusal names the refused fields. It reports
 * unsaved input while the token field holds text, the address is another non-empty one or a save runs. Uses the page service of the
 * card.
 * @param connection - The connection whose credentials change
 * @param mode - 'secret' replaces the token, 'address' changes the address and the token
 * @param done - Emits once the change is saved
 * @param closed - Emits when the owner closes the form
 * @param address - The text of the address field
 * @param entryFilled - True while the token field holds text; the token itself stays in the field
 */
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  input,
  OnInit,
  output,
  signal,
  viewChild,
  Injector,
} from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { McpClientPageService } from '../connections/mcp-client-page.service';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';
import { McpClientCredentialEdit } from '../connections/mcp-client-credential-edit.interface';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

@Component({
  selector: 'kc-mcp-client-credentials-form',
  imports: [TranslateModule],
  templateUrl: './kc-mcp-client-credentials-form.component.html',
  styleUrl: './kc-mcp-client-credentials-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientCredentialsFormComponent implements OnInit {
  readonly connection = input.required<McpClientConnection>();
  readonly mode = input.required<McpClientCredentialEdit['mode']>();
  readonly done = output<void>();
  readonly closed = output<void>();

  protected readonly page = inject(McpClientPageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly secretInput = viewChild<ElementRef<HTMLInputElement>>('secretInput');

  protected readonly entryFilled = signal(false);
  protected readonly address = signal('');
  protected readonly busy = signal(false);
  protected readonly result = signal<McpClientWriteResult | null>(null);

  constructor() {
    kcReportUnsavedInput({ input: () => this.busy() || this.entryFilled() || this.changedAddress() });
    focusAfterRender(inject(Injector), inject<ElementRef<HTMLElement>>(ElementRef).nativeElement, 'input');
  }

  ngOnInit(): void {
    this.address.set(this.connection().baseUrl);
  }

  protected save(): void {
    const field = this.secretInput()?.nativeElement;
    if (this.busy() || field === undefined) return;
    const secret = field.value;
    field.value = '';
    this.entryFilled.set(false);
    const id = this.connection().id;
    const write: Observable<McpClientWriteResult> =
      this.mode() === 'address' ? this.page.changeEndpoint(id, this.address(), secret) : this.page.replaceSecret(id, secret, this.connection().name);
    this.busy.set(true);
    this.result.set(null);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded || result.handledByApp === true) return;
        this.result.set(result);
        if (result.errorKey === null && Object.keys(result.fieldErrorKeys).length === 0) this.done.emit();
      });
  }

  protected readEntry(): void {
    this.entryFilled.set((this.secretInput()?.nativeElement.value ?? '') !== '');
  }

  protected close(): void {
    const field = this.secretInput()?.nativeElement;
    if (field !== undefined) field.value = '';
    this.closed.emit();
  }

  private changedAddress(): boolean {
    return this.address() !== '' && this.address() !== this.connection().baseUrl;
  }
}
