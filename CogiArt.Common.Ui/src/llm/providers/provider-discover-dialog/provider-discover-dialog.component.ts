// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog "Anbieter entdecken": asks the API which known providers are not stored yet (it checks each address without a key),
 * lists them with a checkbox, the name, the address, whether a key is needed and whether the address answered, and creates
 * the chosen ones one after the other, switched off and without a key. A provider that does not answer cannot be chosen.
 * The list loads when the dialog opens and the dialog can be closed meanwhile (the request is dropped); while the creating
 * runs it cannot be closed or started again. After it the dialog lists what happened to each provider and tells the owner to
 * open the new providers, enter the key and switch them on. A 401 closes the dialog without a text; when the dialog is
 * destroyed during the creating (also when the page ends), no confirmation follows (KC_NOTIFIER.success with common.saved, as the
 * notifier takes no count; the count stands in the status line). When the creating has ended, the status line
 * says how many providers were added (a screen reader announces it) and the focus moves to the close button. Open it with
 * KC_DIALOG_OPENER and the injector of the page, so it shares the page service.
 * Only when the app offers a web search (KC_LLM_WEB_SEARCH) and the owner clicks the globe command, the app also searches the web for more providers (one request, up to a minute;
 * the dialog stays closable and the request is dropped when it goes). The new candidates are added after the catalog ones,
 * the choices stay, and the status line says what became of the search. A web candidate is marked as unverified on its row,
 * and while one is listed a visible warning says that its address can be fake.
 * @param webSearchOffered - True when the app names at least one provider whose web search it uses (KC_LLM_WEB_SEARCH); without
 *   one the globe is not shown
 * @param searchProviders - Those provider names as the app gives them, joined for the text that says when the search works
 * @param loading - True while the list loads
 * @param busy - True while the chosen providers are created
 * @param searching - True while the web search runs
 * @param finished - True when the creating has ended
 * @param errorKey - i18n key of the error text of the list that failed to load; null when it loaded
 * @param searchErrorKey - i18n key of the error text of the last web search request that failed; null when it answered
 * @param searchOutcome - What became of the last web search; null before the first one answered
 * @param searchFoundCount - How many web candidates the last web search added to the list
 * @param candidates - The providers that can be added, catalog candidates first
 * @param selectedIds - The ids of the chosen providers
 * @param results - What happened to each provider, in the order they were created; empty before the creating
 */
import { kcDisplayAddress } from '../../../core/address/kc-display-address.helper';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { KcRefuseHeldKeyDirective } from '../../../core/refuse-held-key/kc-refuse-held-key.directive';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { CandidateImportResult } from '../../shared/candidate-import-result.interface';
import { httpsLinkOf } from '../https-link.helper';
import { mergeProviderCandidates } from '../../shared/merge-provider-candidates.helper';
import { ProviderCandidate } from '../../shared/provider-candidate.interface';
import { WebSearchAvailability } from '../../shared/web-search-availability.type';
import {
  CONNECTIVITY_ICONS,
  CONNECTIVITY_TEXT_KEYS,
  DOCS_ICON,
  IMPORT_STATUS_ICONS,
  IMPORT_STATUS_TEXT_KEYS,
  UNREACHABLE,
  WEB_RISK_ICON,
  WEB_SEARCH_DONE,
  WEB_SEARCH_ICON,
  WEB_SEARCH_NOTHING_NEW_KEY,
  WEB_SEARCH_PROVIDER_SEPARATOR,
  WEB_SEARCH_TEXT_KEYS,
  WEB_SOURCE,
} from './provider-discover.constants';
import { COMMON_SAVED_KEY, KC_LLM_WEB_SEARCH, KC_NOTIFIER, KcIconCommandDirective } from '../../../core';
import { KcExplanationComponent } from '../../../core/explanation';
import { kcReportUnsavedInput } from '../../../core/unsaved-input/kc-report-unsaved-input.helper';

import { AuthErrorKeys } from '../../../auth/shared/auth-error-keys.constants';
import { KcStepUpFormComponent } from '../../../auth/step-up/kc-step-up-form.component';
import { ProviderStepUpService } from '../step-up/provider-step-up.service';

const IMPORTED_KEY = 'ai-settings.provider.discover-imported';

@Component({
  selector: 'kc-llm-provider-discover-dialog',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, FaIconComponent, KcExplanationComponent, KcIconCommandDirective, KcStepUpFormComponent],
  providers: [ProviderStepUpService],
  templateUrl: './provider-discover-dialog.component.html',
  styleUrl: './provider-discover-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcLlmProviderDiscoverDialogComponent {
  protected readonly displayAddress = kcDisplayAddress;
  private readonly page = inject(LlmSettingsPageService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly destroyRef = inject(DestroyRef);

  private readonly closeButton = viewChild<ElementRef<HTMLButtonElement>>('closeButton');

  readonly activeModal = inject(NgbActiveModal);
  readonly stepUp = inject(ProviderStepUpService);
  private waiting = false;
  private readonly webSearchProviders = inject(KC_LLM_WEB_SEARCH);
  readonly webSearchOffered = this.webSearchProviders.length > 0;

  readonly importedKey = IMPORTED_KEY;
  readonly docsIcon = DOCS_ICON;
  readonly connectivityIcons = CONNECTIVITY_ICONS;
  readonly connectivityTextKeys = CONNECTIVITY_TEXT_KEYS;
  readonly importIcons = IMPORT_STATUS_ICONS;
  readonly importTextKeys = IMPORT_STATUS_TEXT_KEYS;
  readonly webSearchIcon = WEB_SEARCH_ICON;
  readonly webRiskIcon = WEB_RISK_ICON;
  readonly webSource = WEB_SOURCE;
  readonly searchProviders = this.webSearchProviders.join(WEB_SEARCH_PROVIDER_SEPARATOR);

  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly searching = signal(false);
  readonly finished = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly searchErrorKey = signal<string | null>(null);
  readonly searchOutcome = signal<WebSearchAvailability | null>(null);
  readonly searchFoundCount = signal(0);
  readonly candidates = signal<readonly ProviderCandidate[]>([]);
  readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  readonly results = signal<readonly CandidateImportResult[]>([]);

  readonly selectedCount = computed(() => this.selectedIds().size);
  readonly createdCount = computed(() => this.results().filter((result) => result.status === 'created').length);
  readonly hasWebCandidates = computed(() => this.candidates().some((candidate) => candidate.source === WEB_SOURCE));
  readonly canSearch = computed(
    () => !this.loading() && !this.busy() && !this.searching() && this.errorKey() === null && this.stepUp.form() === null,
  );
  readonly searchNoticeKey = computed(() => {
    const outcome = this.searchOutcome();
    if (outcome === null) return null;
    return outcome === WEB_SEARCH_DONE && this.searchFoundCount() === 0 ? WEB_SEARCH_NOTHING_NEW_KEY : WEB_SEARCH_TEXT_KEYS[outcome];
  });

  constructor() {
    this.focusCloseWhenFinished();
    kcReportUnsavedInput({ input: () => this.selectedCount() > 0 && !this.finished() });
    this.page
      .discoverProviders()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => {
        this.loading.set(false);
        if (outcome.sessionEnded) {
          this.activeModal.dismiss();
          return;
        }
        this.errorKey.set(outcome.errorKey);
        this.candidates.set(outcome.candidates);
      });
  }

  isSelectable(candidate: ProviderCandidate): boolean {
    return candidate.connectivity !== UNREACHABLE;
  }

  isSelected(providerId: string): boolean {
    return this.selectedIds().has(providerId);
  }

  docsLink(candidate: ProviderCandidate): string | null {
    return httpsLinkOf(candidate.docsUrl);
  }

  toggle(candidate: ProviderCandidate, checked: boolean): void {
    if (this.busy() || !this.isSelectable(candidate)) return;
    const next = new Set(this.selectedIds());
    if (checked) {
      next.add(candidate.providerId);
    } else {
      next.delete(candidate.providerId);
    }
    this.selectedIds.set(next);
  }

  searchWeb(): void {
    if (!this.webSearchOffered || !this.canSearch() || this.finished()) return;
    this.searching.set(true);
    this.searchErrorKey.set(null);
    this.searchOutcome.set(null);
    this.page
      .discoverProviders(true)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => {
        this.searching.set(false);
        if (outcome.sessionEnded) {
          this.activeModal.dismiss();
          return;
        }
        if (outcome.errorKey !== null) {
          this.searchErrorKey.set(outcome.errorKey);
          return;
        }
        const webBefore = this.webCount(this.candidates());
        const merged = mergeProviderCandidates(this.candidates(), outcome.candidates);
        this.candidates.set(merged);
        this.searchFoundCount.set(this.webCount(merged) - webBefore);
        this.searchOutcome.set(outcome.webSearch);
      });
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  close(): void {
    this.activeModal.close(true);
  }

  adopt(): void {
    if (this.busy() || this.searching() || this.finished()) return;
    const done = new Set(this.results().map((result) => result.providerId));
    const chosen = this.candidates().filter(
      (candidate) => !done.has(candidate.providerId) && this.isSelectable(candidate) && this.isSelected(candidate.providerId),
    );
    if (chosen.length === 0) return;
    this.import(chosen);
  }

  /** After the confirmation the series goes on with what is chosen now; what exists already is skipped. */
  steppedUp(): void {
    if (!this.waiting) return;
    this.waiting = false;
    this.stepUp.close();
    this.searchErrorKey.set(null);
    this.adopt();
  }

  private import(chosen: readonly ProviderCandidate[]): void {
    this.waiting = false;
    this.stepUp.close();
    this.searchErrorKey.set(null);
    this.busy.set(true);
    const subscription = this.page.importProviders(chosen).subscribe({
      next: (result) => {
        if (result.freshSignInRequired) {
          this.waiting = true;
          return;
        }
        this.results.update((list) => [...list, result]);
      },
      complete: () => {
        this.busy.set(false);
        if (!this.waiting) {
          this.finish();
          return;
        }
        this.searchErrorKey.set(AuthErrorKeys.FRESH_SIGN_IN);
        this.stepUp.offer();
      },
    });
    this.destroyRef.onDestroy(() => subscription.unsubscribe());
  }

  private webCount(candidates: readonly ProviderCandidate[]): number {
    return candidates.filter((candidate) => candidate.source === WEB_SOURCE).length;
  }

  private focusCloseWhenFinished(): void {
    const injector = inject(Injector);
    effect(() => {
      if (!this.finished()) return;
      afterNextRender(() => this.closeButton()?.nativeElement.focus(), { injector });
    });
  }

  private finish(): void {
    if (this.results().some((result) => result.sessionEnded)) {
      this.activeModal.dismiss();
      return;
    }
    this.finished.set(true);
    const created = this.createdCount();
    if (created > 0) {
      this.notifier.success?.(COMMON_SAVED_KEY);
    }
  }
}
