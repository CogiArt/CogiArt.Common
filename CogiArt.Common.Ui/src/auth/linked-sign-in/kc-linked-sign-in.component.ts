// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an asking app shows instead of its sign-in: <kc-linked-sign-in (signedIn)="..."><ng-template><kc-sign-in-card /></ng-template>
 * </kc-linked-sign-in>. It asks silently once and shows the waiting text meanwhile; the person signs in by a button; the app's own
 * sign-in (the projected template) is created only when nothing else is left, when the person chooses the own password, or at once
 * when the app is not linked to any source (at the house a linked
 * app gets the reason and a sign-in button instead); inside the client shell and with a link it is labelled as the emergency password.
 * @param sourceName - The name of the app that signs in; without it the name the shell gives, without both a text with no name
 * @param retryOnFocus - Ask silently again when the window gets the focus (the bar)
 * @param signedIn - A session exists now; the app loads its session state
 */
import { NgTemplateOutlet } from '@angular/common';
import { booleanAttribute, ChangeDetectionStrategy, Component, computed, contentChild, effect, inject, input, output, TemplateRef, untracked } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellHostService } from '../../core';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcSignInPhase } from './kc-sign-in-phase.constants';
import { SessionStateService } from '../shared/session-state.service';

@Component({
  selector: 'kc-linked-sign-in',
  imports: [NgTemplateOutlet, TranslateModule],
  templateUrl: './kc-linked-sign-in.component.html',
  styleUrl: './kc-linked-sign-in.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:focus)': 'onFocus()' },
})
export class KcLinkedSignInComponent {
  readonly sourceName = input<string | null>(null);
  readonly retryOnFocus = input(false, { transform: booleanAttribute });
  readonly signedIn = output<void>();
  protected readonly ownSignIn = contentChild.required(TemplateRef);
  protected readonly phases = KcSignInPhase;
  private readonly session = inject(SessionStateService);
  protected readonly atHouse = computed(() => this.session.state()?.signInAtHouse === true);
  private readonly linked = inject(KcLinkedSignInService);
  protected readonly connection = this.linked.connection;
  private readonly shellHost = inject(KcShellHostService);
  protected readonly phase = this.linked.phase;
  protected readonly tooMany = this.linked.tooMany;
  /** "Emergency password" only when there is something else to sign in with. */
  protected readonly labelled = computed(
    () => this.shellHost.isHosted() && (typeof this.linked.connection() === 'string' || this.phase() === KcSignInPhase.SOURCE_UNREACHABLE),
  );
  protected readonly showsOwnSignIn = computed(() => {
    const phase = this.phase();
    if (phase === KcSignInPhase.OWN_SIGN_IN || phase === KcSignInPhase.OWN_CHOSEN || phase === KcSignInPhase.SOURCE_UNREACHABLE) return true;
    return this.linked.connection() === null && (phase === KcSignInPhase.NEEDS_PERSON || phase === KcSignInPhase.WAITING);
  });
  protected readonly name = computed(() => this.sourceName() ?? this.linked.sourceName());

  constructor() {
    if (this.shellHost.isHosted()) this.linked.loadSource();
    void this.linked.open();
    effect(() => {
      if (this.linked.phase() === KcSignInPhase.SIGNED_IN) untracked(() => this.signedIn.emit());
    });
  }

  /** At the house a linked app gets a button to try again; its sign-in card could only say that it is not connected. */
  protected retriesAtHouse(): boolean {
    return this.atHouse() && this.linked.takesPart() && this.connection() !== null;
  }

  protected signIn(): void {
    void this.linked.signIn();
  }

  protected useOwnPassword(event: Event): void {
    event.preventDefault();
    this.linked.useOwnPassword();
  }

  protected backToShared(event: Event): void {
    event.preventDefault();
    this.signIn();
  }

  protected onFocus(): void {
    if (this.retryOnFocus()) void this.linked.retryQuietly();
  }
}
