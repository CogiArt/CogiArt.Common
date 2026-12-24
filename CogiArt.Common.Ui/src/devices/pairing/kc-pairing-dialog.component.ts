// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pairing panel of the device card (kc-pairing-dialog, shown inside the card, no modal): the owner names the device to come (optional,
 * at most 40 characters) and, when the app offers more than one scope, picks its scope; "Show code" asks the API for a one-time code
 * (a fresh sign-in may be asked for first, the app's step-up handles that). The code is shown large in two groups with a countdown, a
 * copy button and, when the app has a link scheme, a button that hands the link to the system so the app's client opens (the code
 * never enters the address of this page). While the code waits the panel asks for its state every two seconds: paired ends the panel
 * with the new device, burnt or expired shows why and offers a new code; a code being written (Reserved) still waits. Closing the panel or leaving the page cancels a waiting code (best effort, without a message) and drops it from memory.
 * @param settings - The settings of the Devices area (scopes, link scheme, server origin)
 * @param paired - Emits the id of the device made from the code
 * @param closed - Emits when the owner closes the panel
 * @param label - The text of the field "Name"
 * @param scopeChoice - The scope the owner picked; null while the default is in force
 * @param created - The waiting code with its expiry and link; null before a code or after the end
 * @param ended - The state that ended the code (Burnt, Expired); null while none
 * @param nowMs - The clock of the countdown
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, output, signal } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { KcIconCommandDirective } from '../../core';
import { copyToClipboard } from '../../mcp/shared/copy-to-clipboard.helper';
import { DevicePageService } from '../card/device-page.service';
import { DEVICES_ICONS } from '../card/devices-icons.constants';
import { CreatedPairingCode } from '../shared/created-pairing-code.interface';
import { DevicesLimits } from '../shared/devices-limits.constants';
import { DevicesSettings } from '../shared/devices-settings.interface';
import { PairingCodeState } from '../shared/pairing-code-state.type';
import { formatRemaining, remainingSeconds } from './remaining-time.helper';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';
import { KcKeepPageService } from '../../core/shell/kc-keep-page.service';
import { KcStepUpAgainComponent } from '../../auth/step-up/kc-step-up-again.component';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';

const SCOPE_NAME_KEY_PREFIX = 'devices.scope-name.';
const LINK_SEPARATOR = '://';
const ENDED_KEYS: Readonly<Partial<Record<PairingCodeState, string>>> = {
  Burnt: 'devices.pairing.burnt',
  Expired: 'devices.pairing.expired',
  None: 'devices.pairing.expired',
};
const COPIED_RESET_MS = 2000;
const STILL_WAITING: ReadonlySet<PairingCodeState> = new Set<PairingCodeState>(['Waiting', 'Reserved']);

@Component({
  selector: 'kc-pairing-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcStepUpAgainComponent],
  templateUrl: './kc-pairing-dialog.component.html',
  styleUrl: './kc-pairing-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcPairingDialogComponent {
  private readonly page = inject(DevicePageService);
  private readonly document = inject(DOCUMENT);
  private readonly keptPage = inject(KcKeepPageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly icons = DEVICES_ICONS;
  protected readonly labelMaxLength = DevicesLimits.LABEL_MAX_LENGTH;

  readonly settings = input.required<DevicesSettings>();
  readonly paired = output<string>();
  readonly closed = output<void>();

  protected readonly label = signal('');
  protected readonly scopeChoice = signal<string | null>(null);
  protected readonly created = signal<CreatedPairingCode | null>(null);
  protected readonly ended = signal<PairingCodeState | null>(null);
  protected readonly busy = signal(false);
  protected readonly copied = signal(false);
  protected readonly labelErrorKey = signal<string | null>(null);
  protected readonly scopeErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly repeat = signal<(() => void) | null>(null);
  protected readonly nowMs = signal(Date.now());

  protected readonly scopes = computed(() => this.settings().scopes);
  protected readonly scope = computed(() => this.scopeChoice() ?? this.settings().defaultScope ?? this.scopes()[0] ?? null);
  protected readonly remaining = computed(() => {
    const created = this.created();
    return created === null ? null : formatRemaining(remainingSeconds(created.expiresUtc, this.nowMs()));
  });
  protected readonly endedKey = computed(() => {
    const ended = this.ended();
    return ended === null ? null : (ENDED_KEYS[ended] ?? null);
  });
  protected readonly canOpen = computed(() => {
    const link = this.created()?.link ?? null;
    const scheme = this.settings().linkScheme;
    return link !== null && scheme !== null && link.startsWith(scheme + LINK_SEPARATOR);
  });

  private tickTimer: ReturnType<typeof setInterval> | null = null;
  private pollTimer: ReturnType<typeof setInterval> | null = null;
  private copiedTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    kcReportUnsavedInput({ input: () => this.created() === null && this.label().trim() !== '', once: () => this.busy() || this.isWaiting() });
    this.destroyRef.onDestroy(() => {
      if (this.isWaiting()) this.page.cancelCode().subscribe();
      this.stopTimers();
      if (this.copiedTimer !== null) clearTimeout(this.copiedTimer);
    });
  }

  protected scopeNameKey(scope: string): string {
    return SCOPE_NAME_KEY_PREFIX + scope;
  }

  protected showCode(): void {
    this.requestCode(this.label(), this.scopes().length > 1 ? this.scope() : null);
  }

  private requestCode(label: string, scope: string | null): void {
    if (this.busy()) return;
    this.repeat.set(null);
    this.labelErrorKey.set(null);
    this.scopeErrorKey.set(null);
    this.errorKey.set(null);
    this.busy.set(true);
    this.page
      .createCode(label, scope)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ created, result }) => {
        this.labelErrorKey.set(result.labelErrorKey);
        this.scopeErrorKey.set(result.scopeErrorKey);
        this.errorKey.set(result.errorKey);
        if (result.errorKey === AuthErrorKeys.FRESH_SIGN_IN) this.repeat.set(() => this.requestCode(label, scope));
        if (created === null) return;
        this.ended.set(null);
        this.created.set(created);
        this.startTimers();
        this.focus('#kc-pairing-copy');
      });
  }

  protected proven(): void {
    const repeat = this.repeat();
    this.repeat.set(null);
    repeat?.();
  }

  protected cancelProof(): void {
    this.repeat.set(null);
    this.errorKey.set(null);
  }

  protected newCode(): void {
    this.created.set(null);
    this.ended.set(null);
    this.focus('#kc-pairing-label');
  }

  protected async copyCode(): Promise<void> {
    const created = this.created();
    if (created === null || !(await copyToClipboard(created.code))) return;
    this.copied.set(true);
    if (this.copiedTimer !== null) clearTimeout(this.copiedTimer);
    this.copiedTimer = setTimeout(() => this.copied.set(false), COPIED_RESET_MS);
  }

  protected openClient(): void {
    const link = this.created()?.link ?? null;
    if (link !== null && this.canOpen()) this.keptPage.run(() => this.document.location.assign(link));
  }

  protected close(): void {
    const waiting = this.isWaiting();
    this.stopTimers();
    this.created.set(null);
    this.label.set('');
    if (waiting) this.page.cancelCode().subscribe();
    this.closed.emit();
  }

  private focus(selector: string): void {
    focusAfterRender(this.injector, this.focusRoot, selector);
  }

  private isWaiting(): boolean {
    return this.created() !== null && this.ended() === null;
  }

  private startTimers(): void {
    this.stopTimers();
    this.nowMs.set(Date.now());
    this.tickTimer = setInterval(() => this.nowMs.set(Date.now()), DevicesLimits.TICK_INTERVAL_MS);
    this.pollTimer = setInterval(() => this.poll(), DevicesLimits.POLL_INTERVAL_MS);
  }

  private stopTimers(): void {
    if (this.tickTimer !== null) clearInterval(this.tickTimer);
    if (this.pollTimer !== null) clearInterval(this.pollTimer);
    this.tickTimer = null;
    this.pollTimer = null;
  }

  private poll(): void {
    this.page
      .codeStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((status) => {
        if (status === null || this.created() === null) return;
        if (status.state === 'Paired' && status.deviceId !== null) {
          this.stopTimers();
          this.created.set(null);
          this.label.set('');
          this.paired.emit(status.deviceId);
          return;
        }
        if (!STILL_WAITING.has(status.state) && status.state !== 'Paired') {
          this.stopTimers();
          this.ended.set(status.state);
        }
      });
  }
}
