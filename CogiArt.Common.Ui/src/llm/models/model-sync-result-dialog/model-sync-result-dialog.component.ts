// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog "Ergebnis des Modell-Abgleichs": what a model update did, in words. A summary line on top (the models newly
 * switched on, the models stored but switched off because their test failed, and the models switched off because the provider no
 * longer lists them; the three counts are not added together), then one entry per provider with its counts, the plain-language
 * reason when the provider was skipped, and a line when its list was incomplete (so nothing was switched off). It names the model
 * the update made the default (when none was set) and every provider that holds a key but is switched off; the general sentence
 * "no provider is switched on" only comes when there is neither a provider line nor such a provider. The dialog only
 * shows the answer it was given and has no request of its own. Open it with KC_DIALOG_OPENER and the injector of the card, so
 * it shares the page service (the provider names).
 * @param result - The answer of the model update; null until configure was called
 * @param lines - One entry per provider of the answer
 * @param totals - The three counts over all providers
 * @param switchedOffNames - The names of the providers that hold a key but are switched off
 */
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcTimestampPipe } from '../../../core';
import { LanguageService } from '../../../language';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { modelSyncLines, modelSyncTotals, switchedOffWithKeyNames } from '../../shared/model-sync-lines.helper';
import { ModelSyncResult } from '../../shared/model-sync-result.interface';
import { skippedTextKey } from '../../shared/model-sync-text-keys.helper';
import { MODEL_SYNC_ICONS } from './model-sync-icons.constants';

@Component({
  selector: 'kc-llm-model-sync-result-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcTimestampPipe],
  templateUrl: './model-sync-result-dialog.component.html',
  styleUrl: './model-sync-result-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmModelSyncResultDialogComponent {
  private readonly page = inject(LlmSettingsPageService);

  readonly activeModal = inject(NgbActiveModal);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = MODEL_SYNC_ICONS;
  protected readonly skippedKey = skippedTextKey;

  readonly result = signal<ModelSyncResult | null>(null);
  protected readonly lines = computed(() => {
    const answer = this.result();
    return answer ? modelSyncLines(answer, this.page.providers()) : [];
  });
  protected readonly switchedOffNames = computed(() => {
    const answer = this.result();
    return answer ? switchedOffWithKeyNames(answer, this.page.providers()) : [];
  });
  protected readonly totals = computed(() => {
    const answer = this.result();
    return answer ? modelSyncTotals(answer) : { newModels: 0, failedModels: 0, deactivatedModels: 0 };
  });

  configure(result: ModelSyncResult): void {
    this.result.set(result);
  }

  close(): void {
    this.activeModal.close();
  }
}
