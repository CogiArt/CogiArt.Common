// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The AI section of an app's settings page (kc-llm-settings-section): what the AI provider receives (the app's intro and its
 * explanation), a notice when the default model cannot answer, and the cards providers, models, model per task, the app's own cards
 * (projected content, e.g. its general settings) and the log of the model update. A projected card with the attribute
 * kcBeforeProviders stands before the providers card instead, so it also comes first in the tab order (e.g. the source card of app-link). It provides the LlmSettingsPageService, which the
 * cards and their dialogs share and which ends with the section; it loads the lists, the log and the lock state when the section opens.
 * Inside a frame the cards are only shown when a window takes their protected steps (windowAt); without it only the task models.
 * @param windowAt - The server whose small window takes the protected steps inside a frame; null otherwise
 * @param loaded - Emits once, when the first load of the lists has ended (answered or failed), so the page can scroll again after the cards have grown
 */
import { faPen } from '@fortawesome/free-solid-svg-icons';
import { safeWebAddress } from '../../../core/web-address/safe-web-address.helper';
import { kcOwnPageOpener } from '../../../frame/own-page/kc-own-page-opener.helper';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { KcIconCommandDirective } from '../../../core';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, OnInit, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcExplanationComponent } from '../../../core/explanation';
import { KC_FRAME_OUTSIDE } from '../../../frame/outside/kc-frame-outside.token';
import { KcOwnPageNoteComponent } from '../../../frame/own-page/kc-own-page-note.component';
import { KcSettingsCardComponent } from '../../../frame/settings-card/kc-settings-card.component';
import { KcLlmModelsCardComponent } from '../../models/kc-llm-models-card/kc-llm-models-card.component';
import { KcLlmProvidersCardComponent } from '../../providers/kc-llm-providers-card/kc-llm-providers-card.component';
import { KcLlmSyncLogCardComponent } from '../../sync-log/kc-llm-sync-log-card/kc-llm-sync-log-card.component';
import { KcLlmTaskModelsCardComponent } from '../../tasks/kc-llm-task-models-card/kc-llm-task-models-card.component';
import { LlmTask } from '../../shared/llm-task.interface';
import { taskNoModelTexts } from '../../shared/task-no-model-texts.helper';
import { KcLlmUsageLineComponent } from '../../usage/kc-llm-usage-line/kc-llm-usage-line.component';
import { KcLlmUnassignedTasksComponent } from '../kc-llm-unassigned-tasks/kc-llm-unassigned-tasks.component';
import { LlmSettingsPageService } from '../llm-settings-page.service';

const NO_DEFAULT_KEY = 'ai-settings.readiness.no-default';

@Component({
  selector: 'kc-llm-settings-section',
  imports: [
    TranslateModule,
    KcExplanationComponent,
    KcLlmUnassignedTasksComponent,
    KcLlmProvidersCardComponent,
    KcLlmModelsCardComponent,
    KcLlmTaskModelsCardComponent,
    KcLlmSyncLogCardComponent,
    FaIconComponent,
    KcIconCommandDirective,
    KcOwnPageNoteComponent,
    KcSettingsCardComponent,
    KcLlmUsageLineComponent,
  ],
  providers: [LlmSettingsPageService],
  templateUrl: './kc-llm-settings-section.component.html',
  styleUrl: './kc-llm-settings-section.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmSettingsSectionComponent implements OnInit {
  protected readonly page = inject(LlmSettingsPageService);
  /** Inside a frame around several apps the providers stand on the shared page and nothing of this can be changed: only what answers is shown. */
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  protected readonly framed = this.outside !== null;
  /** Without a known address of the app there is nowhere to lead, so no command is shown. */
  protected readonly leads = safeWebAddress(this.outside?.ownAddress ?? null) !== null;
  protected readonly openOwnPage = kcOwnPageOpener();
  protected readonly ownPageIcon = faPen;
  protected readonly noModelTexts = taskNoModelTexts;
  readonly windowAt = input<string | null>(null);
  readonly loaded = output<void>();

  protected readonly unassigned = computed<readonly LlmTask[]>(() => {
    if (this.page.defaultModelWarning()?.reasonKey !== NO_DEFAULT_KEY) return [];
    const without = this.page.tasks().filter((task) => task.fallbackToDefault !== false && task.effectiveModelId === null);
    return without.every((task) => task.modelId === null) ? without : [];
  });

  constructor() {
    let seenLoading = false;
    let announced = false;
    effect(() => {
      const loading = this.page.loading();
      if (loading) {
        seenLoading = true;
      } else if (seenLoading && !announced) {
        announced = true;
        this.loaded.emit();
      }
    });
  }

  ngOnInit(): void {
    this.page.load();
    if (this.framed && this.windowAt() === null) return;
    this.page.loadSyncLog();
    if (!this.framed) this.page.loadAdministration();
  }
}
