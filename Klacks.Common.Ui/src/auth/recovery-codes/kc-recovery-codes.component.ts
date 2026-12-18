// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows new recovery codes once (after the authenticator set-up or a renewal): a warning that they are not shown again, the list in a
 * monospace block, a copy button for all of them and a button that confirms they are kept safe and removes them from the page (output
 * dismissed). The codes live only in the input of this component, never in a storage or a log.
 * @param codes - The recovery codes to show
 */
import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective } from '../../core';
import { copyText } from '../shared/copy-text.helper';
import { AUTH_ICONS } from '../shared/auth-icons.constants';

const LINE_BREAK = '\n';

@Component({
  selector: 'kc-recovery-codes',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-recovery-codes.component.html',
  styleUrl: './kc-recovery-codes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcRecoveryCodesComponent {
  readonly codes = input.required<readonly string[]>();
  readonly dismissed = output<void>();
  protected readonly icons = AUTH_ICONS;
  protected readonly copied = signal(false);

  protected async copy(): Promise<void> {
    this.copied.set(await copyText(this.codes().join(LINE_BREAK)));
  }
}