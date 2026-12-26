// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Modal body of the own proof: password and authenticator code for exactly the request that waits; it closes with both and keeps
 * neither. The code field goes once it is known that no authenticator is set up; until that is known nothing is confirmed. With a
 * passkey offered there are no fields, only confirm (closes with 'passkey') and cancel; outside a small window a way to password
 * and code stays (closes with 'password'). Passkeys that belong to another address are not offered: the address is named. The other
 * modes only tell why the request cannot be confirmed now.
 * @param question - Mode, the action that names what is confirmed, and the error of the last try
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { DataPasskeyService } from '../passkey/data-passkey.service';
import { KcPasskeyBrowser } from '../passkey/kc-passkey-browser.service';
import { inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { KcOwnProofQuestion } from './kc-own-proof-question.interface';
import { KC_OWN_PROOF_SMALL_WINDOW } from './kc-own-proof-small-window.token';
import { KcOwnProof } from './kc-own-proof.interface';

@Component({
  selector: 'kc-own-proof-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule],
  templateUrl: './kc-own-proof-dialog.component.html',
  styleUrl: './kc-own-proof-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOwnProofDialogComponent {
  protected readonly activeModal = inject(NgbActiveModal);
  private readonly injector = inject(Injector);
  private readonly api = inject(DataAuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly passkeys = inject(DataPasskeyService);
  private readonly view = inject(DOCUMENT).defaultView;
  protected readonly smallWindow = inject(KC_OWN_PROOF_SMALL_WINDOW);
  private readonly available = inject(KcPasskeyBrowser).available;
  protected readonly passkeyReady = signal(false);
  /** Where the passkeys work, when that is not here. */
  protected readonly otherAddress = signal<string | null>(null);
  protected readonly unsupported = !this.available;
  private readonly root = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly question = signal<KcOwnProofQuestion>({ mode: 'confirm', action: null, errorKey: null });
  protected readonly password = signal('');
  protected readonly code = signal('');
  protected readonly codeWanted = signal(true);
  protected readonly authenticatorKnown = signal(false);
  protected readonly inputValue = inputValue;

  configure(question: KcOwnProofQuestion): void {
    this.question.set(question);
    focusAfterRender(this.injector, this.root, question.mode === 'confirm' ? 'input' : 'button');
    if (question.mode === 'confirm') this.readAuthenticator();
    if (question.mode === 'passkey') this.readAddress();
  }

  protected usePasskey(): void {
    if (this.passkeyReady()) this.activeModal.close('passkey');
  }

  private readAddress(): void {
    this.passkeys
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ address }) => {
          const here = this.view?.location.origin;
          if (URL.canParse(address) && new URL(address).origin !== here) this.otherAddress.set(address);
          else this.passkeyReady.set(this.available);
        },
        error: () => this.passkeyReady.set(this.available),
      });
  }

  protected submit(): void {
    if (this.password() === '' || !this.authenticatorKnown()) return;
    const code = this.code().trim();
    const proof: KcOwnProof = { password: this.password(), code: code === '' ? undefined : code };
    this.password.set('');
    this.code.set('');
    this.activeModal.close(proof);
  }

  private readAuthenticator(): void {
    this.api
      .secondFactor()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => {
          this.codeWanted.set(status.totpEnabled !== false);
          this.authenticatorKnown.set(true);
        },
        // Without the state the code field stays: an owner with an authenticator needs it.
        error: () => this.authenticatorKnown.set(true),
      });
  }
}
