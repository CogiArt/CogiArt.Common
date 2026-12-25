// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modell-Abgleich" of the AI settings (kc-llm-sync-log-card; it injects the LlmSettingsPageService of its page): the newest rows of the log of the model update, one row per provider and update
 * that newly stored, failed or switched off at least one model. A row shows when, which provider and three counts (new models
 * switched on, models stored but switched off because their test failed, models switched off because the provider no longer
 * lists them), each as an icon with the number and a text for tooltip and screen reader. A row is a button
 * (aria-expanded, aria-controls) that opens the detail: the model names of the three counts and the test calls, each with
 * passed or failed in words, the category of a failure in plain words and the time it took. The log loads when the section
 * opens and again after every update; a failure to load shows its own text with a command to load again. The card says
 * what a row is, how many rows it shows and the app keeps, and that the update only switches off models it created itself.
 * @param expandedIds - The ids of the rows whose detail is open
 */
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcTimestampPipe } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { LanguageService } from '../../../language';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmLimits } from '../../shared/llm-limits.constants';
import { errorKindTextKey } from '../../shared/model-sync-text-keys.helper';
import { formatMilliseconds } from '../format-milliseconds.helper';
import { SYNC_LOG_ICONS } from '../sync-log-icons.constants';

const DETAIL_ID_PREFIX = 'kc-sync-log-detail-';

@Component({
  selector: 'kc-llm-sync-log-card',
  imports: [TranslateModule, FaIconComponent, KcTimestampPipe, KcExplanationComponent],
  templateUrl: './kc-llm-sync-log-card.component.html',
  styleUrl: './kc-llm-sync-log-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmSyncLogCardComponent {
  protected readonly page = inject(LlmSettingsPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = SYNC_LOG_ICONS;
  protected readonly errorKindKey = errorKindTextKey;
  protected readonly hintParams = { shown: LlmLimits.SYNC_LOG_LIMIT, kept: LlmLimits.SYNC_LOG_KEPT };

  protected readonly expandedIds = signal<ReadonlySet<string>>(new Set());
  protected readonly latestProblems = computed(() => {
    const seen = new Set<string>();
    return this.page.syncLog().filter((entry) => {
      if (seen.has(entry.providerId)) return false;
      seen.add(entry.providerId);
      return entry.failedModelsCount > 0 || entry.deactivatedModelsCount > 0;
    });
  });

  protected isExpanded(id: string): boolean {
    return this.expandedIds().has(id);
  }

  protected detailId(id: string): string {
    return `${DETAIL_ID_PREFIX}${id}`;
  }

  protected duration(milliseconds: number): string {
    return formatMilliseconds(milliseconds, this.language());
  }

  protected toggle(id: string): void {
    const next = new Set(this.expandedIds());
    if (!next.delete(id)) next.add(id);
    this.expandedIds.set(next);
  }

  protected reload(): void {
    this.page.loadSyncLog();
  }
}
