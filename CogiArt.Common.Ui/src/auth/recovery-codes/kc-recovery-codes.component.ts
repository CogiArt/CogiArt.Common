// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows new recovery codes once (after the authenticator set-up or a renewal): a warning that they are not shown again, the list in a
 * monospace block, a copy button for all of them and a button that confirms they are kept safe and removes them from the page (output
 * dismissed). Until then it reports them as a value shown once, so leaving the page asks first. The codes live only in the input of this
 * component, never in a storage or a log.
 * @param codes - The recovery codes to show
 * @param keptCopy - All codes reached the clipboard
 */
import { ChangeDetectionStrategy, Component, input, output, signal, ElementRef, inject, Injector, OnChanges } from '@angular/core';
import { focusAfterRender } from '../../core/focus/kc-focus-after-render.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective } from '../../core';
import { copyText } from '../shared/copy-text.helper';
import { AUTH_ICONS } from '../shared/auth-icons.constants';
import { kcReportUnsavedInput } from '../../core/unsaved-input/kc-report-unsaved-input.helper';

const LINE_BREAK = '\n';

@Component({
  selector: 'kc-recovery-codes',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective],
  templateUrl: './kc-recovery-codes.component.html',
  styleUrl: './kc-recovery-codes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcRecoveryCodesComponent implements OnChanges {
  readonly codes = input.required<readonly string[]>();
  readonly dismissed = output<void>();
  readonly keptCopy = output<void>();
  protected readonly icons = AUTH_ICONS;
  protected readonly copied = signal(false);

  private readonly confirmed = signal(false);

  constructor() {
    kcReportUnsavedInput({ once: () => !this.confirmed() });
    focusAfterRender(inject(Injector), inject<ElementRef<HTMLElement>>(ElementRef).nativeElement, 'button');
  }

  ngOnChanges(): void {
    this.confirmed.set(false);
  }

  protected dismiss(): void {
    this.confirmed.set(true);
    this.dismissed.emit();
  }

  protected async copy(): Promise<void> {
    const done = await copyText(this.codes().join(LINE_BREAK));
    this.copied.set(done);
    if (done) this.keptCopy.emit();
  }
}