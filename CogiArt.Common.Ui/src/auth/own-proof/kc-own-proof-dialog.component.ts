// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Modal body of the own proof: password and authenticator code for exactly the request that waits; it closes with both and keeps
 * neither. The code field goes once it is known that no authenticator is set up; until that is known nothing is confirmed. The other modes only tell why the
 * request cannot be confirmed now.
 * @param question - Mode, the action that names what is confirmed, and the error of the last try
 */
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { inputValue } from '../shared/auth-form.helper';
import { DataAuthService } from '../shared/data-auth.service';
import { KcOwnProofQuestion } from './kc-own-proof-question.interface';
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
