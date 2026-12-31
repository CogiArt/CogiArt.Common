// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One line of the AI settings (kc-llm-usage-line): the tokens and calls of today, with the number of estimated and failed calls
 * when there are any. It reads once when it appears and shows nothing when the app does not count or the reading fails.
 * @param language - UI language, for the number format and the singular
 * @param line - What the line says; null while nothing is to show
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, of } from 'rxjs';
import { LanguageService } from '../../../language';
import { DataLlmSettingsService } from '../../shared/data-llm-settings.service';
import { llmUsageLine } from './llm-usage-line.helper';

@Component({
  selector: 'kc-llm-usage-line',
  imports: [TranslateModule],
  templateUrl: './kc-llm-usage-line.component.html',
  styleUrl: './kc-llm-usage-line.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmUsageLineComponent {
  private readonly language = inject(LanguageService).language;
  private readonly usage = toSignal(inject(DataLlmSettingsService).usageToday().pipe(catchError(() => of(null))), {
    initialValue: null,
  });

  protected readonly line = computed(() => llmUsageLine(this.usage(), this.language()));
}
