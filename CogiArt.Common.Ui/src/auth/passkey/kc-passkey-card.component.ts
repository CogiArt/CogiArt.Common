// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Passkeys": the owner's passkeys with name, creation and last use; adds one (name, then the browser's passkey dialog) and
 * removes one. Adding and removing ask for password and code through the own proof. The card hides where the API has no passkeys, and
 * adds nothing where the passkeys belong to another address. It says how to get in when every passkey is lost. Inside the frame
 * around the apps it shows nothing and calls nothing: passkeys are managed on the own page.
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, from, Observable, switchMap } from 'rxjs';
import { HttpStatus, KcTimestampPipe, problemTitle } from '../../core';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { LanguageService } from '../../language';
import { inputValue } from '../shared/auth-form.helper';
import { DataPasskeyService } from './data-passkey.service';
import { KcPasskeyBrowser } from './kc-passkey-browser.service';
import { KcPasskeyList } from './kc-passkey-list.interface';
import { KcPasskey } from './kc-passkey.interface';

export const KC_PASSKEY_NAME_MAX = 64;

@Component({
  selector: 'kc-passkey-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcTimestampPipe],
  templateUrl: './kc-passkey-card.component.html',
  styleUrl: './kc-passkey-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcPasskeyCardComponent implements OnInit {
  private readonly api = inject(DataPasskeyService);
  private readonly browser = inject(KcPasskeyBrowser);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly destroyRef = inject(DestroyRef);
  protected readonly language = inject(LanguageService).language;
  protected readonly nameMax = KC_PASSKEY_NAME_MAX;
  protected readonly inputValue = inputValue;
  protected readonly list = signal<KcPasskeyList | null>(null);
  private readonly inFrame = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  protected readonly absent = signal(this.inFrame);
  protected readonly loadFailed = signal(false);
  protected readonly name = signal('');
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly unsupported = !this.browser.available;
  protected readonly otherAddress = computed(() => {
    const address = this.list()?.address;
    return address && URL.canParse(address) && new URL(address).origin !== this.view?.location.origin ? address : null;
  });
  protected readonly full = computed(() => {
    const list = this.list();
    return list !== null && list.items.length >= list.maxPasskeys;
  });

  ngOnInit(): void {
    if (!this.inFrame) this.load();
  }

  protected load(): void {
    this.loadFailed.set(false);
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => this.list.set(list),
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === HttpStatus.NOT_FOUND) this.absent.set(true);
          else this.loadFailed.set(true);
        },
      });
  }

  protected add(): void {
    const name = this.name().trim();
    if (name === '') return;
    this.send(
      this.api.options().pipe(
        switchMap(({ challengeId, options }) =>
          from(this.browser.create(options)).pipe(switchMap((credential) => this.api.register(challengeId, name, credential))),
        ),
      ),
      () => this.name.set(''),
    );
  }

  protected remove(passkey: KcPasskey): void {
    this.send(this.api.remove(passkey.id, passkey.name), () => undefined);
  }

  private send(call: Observable<unknown>, done: () => void): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    call
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        complete: () => {
          done();
          this.load();
        },
        error: (error: unknown) => this.errorKey.set(this.keyFor(error)),
      });
  }

  private keyFor(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) return 'auth.passkey.browser-refused';
    if (error.status === HttpStatus.CONFLICT && problemTitle(error.error) === 'limitReached') return 'auth.passkey.limit';
    // The own proof was cancelled: nothing happened.
    if (error.status === HttpStatus.FORBIDDEN) return 'auth.passkey.not-confirmed';
    return 'auth.passkey.failed';
  }
}
