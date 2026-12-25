// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The content of an app's dialog for a change that needs the owner's proof at the house. In a plain browser a real link opens the
 * return page in a tab of its own with a value of 128 bits; the component says yes to that tab once per click and repeats the
 * app's call when the tab reports the very attempt it started. Inside the client shell it asks through the shell instead. It has no
 * password field and keeps nothing in a storage. The app keeps its dialog open while the call is still refused.
 * @param cancellable - False where the surrounding form has its own way out
 * @param confirmed - Repeat the call: the proof was given, or the owner chose to try again
 * @param cancelled - The owner gives up
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellBridgeService, KcShellHostService, KcShellMessage, KcShellMessageType, KcShellSignInMode, KcShellSignInStatus } from '../core';
import { kcHouseTextKey } from '../auth/shared/house-text-key.helper';
import { KC_SIGN_IN_VISIBLE_WAIT_MS } from '../auth/linked-sign-in/kc-linked-sign-in.constants';
import { KC_SHELL_MODE_PARAM, KC_SHELL_SIGN_IN_PATH } from '../core/shell/kc-shell-bridge.constants';
import { KC_HOUSE_RETURN_PATH } from '../house-way/kc-house.constants';
import { DataHouseReturnService } from './data-house-return.service';
import { KcHouseChannel } from './kc-house-channel.interface';
import { KC_HOUSE_CHANNEL } from './kc-house-channel.token';
import { KC_HOUSE_START_AGAIN_KEY, kcHouseFailureKey } from './kc-house-failure.helper';

const VALUE_BYTES = 16;

@Component({
  selector: 'kc-house-proof',
  imports: [TranslateModule],
  template: `
    @let house = name() ?? ('auth.house.name' | translate);
    <p>{{ (hosted && !passes ? 'auth.house.update-client' : 'auth.house.proof.text') | translate: { name: house } }}</p>
    <div role="status">
      @if (problem(); as key) {
        <p>{{ textKey(key, name()) | translate: { name: house } }}</p>
      }
    </div>
    <div class="actions">
      @if (!hosted) {
        <a class="btn btn-primary" id="kc-house-proof-link" [href]="address" target="_blank" rel="noopener" (click)="arm()" (auxclick)="arm()">
          {{ 'auth.house.proof.link' | translate: { name: house } }}
        </a>
      } @else if (passes) {
        <button type="button" class="btn btn-primary" id="kc-house-proof-ask" [disabled]="busy()" (click)="ask()">
          {{ 'auth.house.proof.link' | translate: { name: house } }}
        </button>
      }
      <button type="button" class="btn btn-secondary" id="kc-house-proof-continue" (click)="confirmed.emit()">
        {{ 'auth.house.proof.continue' | translate }}
      </button>
      @if (cancellable()) {
        <button type="button" class="btn btn-link" id="kc-house-proof-cancel" (click)="cancelled.emit()">
          {{ 'auth.house.proof.cancel' | translate }}
        </button>
      }
    </div>
  `,
  styleUrl: './kc-house-proof.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcHouseProofComponent implements OnInit {
  protected readonly textKey = kcHouseTextKey;
  private readonly data = inject(DataHouseReturnService);
  private readonly bridge = inject(KcShellBridgeService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly openChannel = inject(KC_HOUSE_CHANNEL);
  private readonly value = Array.from(globalThis.crypto.getRandomValues(new Uint8Array(VALUE_BYTES)), (byte) => byte.toString(16).padStart(2, '0')).join('');
  private channel: KcHouseChannel | null = null;
  private armed = false;
  private attemptId: string | null = null;
  private asked: { attemptId: string } | null = null;
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly hosted = inject(KcShellHostService).isHosted();
  protected readonly passes = this.bridge.passesSignIn();
  protected readonly address = `${KC_HOUSE_RETURN_PATH}#start.${this.value}`;
  protected readonly name = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);

  readonly cancellable = input(true);
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  ngOnInit(): void {
    this.data
      .source()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (source) => this.name.set(source.name), error: () => this.name.set(null) });
    if (this.hosted) this.listenToShell();
    else this.listenToTabs();
  }

  protected arm(): void {
    this.armed = true;
  }

  protected ask(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.problem.set(null);
    this.bridge.start();
    this.data
      .freshStart()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (start) => {
          this.asked = start;
          this.timer = setTimeout(() => this.unanswered(), KC_SIGN_IN_VISIBLE_WAIT_MS);
          this.bridge.afterListen(() => this.bridge.signal(`${KC_SHELL_SIGN_IN_PATH}?${KC_SHELL_MODE_PARAM}=${KcShellSignInMode.VISIBLE}#${start.request}`));
        },
        error: (error: unknown) => this.fail(kcHouseFailureKey(error)),
      });
  }

  private listenToTabs(): void {
    const channel = this.openChannel();
    this.channel = channel;
    this.destroyRef.onDestroy(() => channel.close());
    channel.listen(({ data }) => {
      const message = data as { type?: unknown; value?: unknown; attemptId?: unknown } | null;
      if (message?.type === 'who' && message.value === this.value && this.armed) {
        this.armed = false;
        this.channel?.postMessage({ type: 'yes', value: this.value });
      } else if (message?.type === 'started' && message.value === this.value && typeof message.attemptId === 'string') {
        this.attemptId = message.attemptId;
      } else if (message?.type === 'fresh' && this.attemptId !== null && message.attemptId === this.attemptId) {
        this.attemptId = null;
        this.confirmed.emit();
      }
    });
  }

  private listenToShell(): void {
    const stop = this.bridge.onMessage((message) => this.answered(message));
    this.destroyRef.onDestroy(() => {
      clearTimeout(this.timer);
      stop();
    });
  }

  private answered(message: KcShellMessage): void {
    const asked = this.asked;
    if (message.type !== KcShellMessageType.SIGN_IN_RESULT || asked === null) return;
    this.asked = null;
    clearTimeout(this.timer);
    if (message.status !== KcShellSignInStatus.DONE) {
      this.fail(message.status === KcShellSignInStatus.REFUSED ? 'auth.house.refused' : KC_HOUSE_START_AGAIN_KEY);
      return;
    }
    this.data
      .finish(asked.attemptId, message.release)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.confirmed.emit();
        },
        error: (error: unknown) => this.fail(kcHouseFailureKey(error)),
      });
  }

  private unanswered(): void {
    this.asked = null;
    this.fail(KC_HOUSE_START_AGAIN_KEY);
  }

  private fail(key: string): void {
    this.busy.set(false);
    this.problem.set(key);
  }
}
