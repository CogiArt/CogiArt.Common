// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an asking app shows instead of its sign-in: <kc-linked-sign-in (signedIn)="..."><ng-template><kc-sign-in-card /></ng-template>
 * </kc-linked-sign-in>. It asks silently once and shows the waiting text meanwhile; the person signs in by a button; the app's own
 * sign-in (the projected template) is created only when nothing else is left, labelled as the emergency password inside the client
 * shell and unchanged in a plain browser.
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
  private readonly linked = inject(KcLinkedSignInService);
  private readonly shellHost = inject(KcShellHostService);
  protected readonly phase = this.linked.phase;
  protected readonly labelled = this.shellHost.isHosted;
  protected readonly name = computed(() => this.sourceName() ?? this.linked.sourceName());

  constructor() {
    void this.linked.open();
    effect(() => {
      if (this.linked.phase() === KcSignInPhase.SIGNED_IN) untracked(() => this.signedIn.emit());
    });
  }

  protected signIn(): void {
    void this.linked.signIn();
  }

  protected onFocus(): void {
    if (this.retryOnFocus()) void this.linked.retryQuietly();
  }
}
