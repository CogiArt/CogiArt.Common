// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the LLM settings section: the providers, the models and the tasks the app declared. Each list loads on its
 * own, so one failing list does not hide the others. A provider change the IT lock refused (403 "providerSettingsLocked") gives
 * the text of the lock and switches the page to the locked state at once (a page opened before the lock was set), without a
 * reload. Every write returns null when it worked, else the i18n key of the
 * error text; it reloads what it changed (a 404 or 409 also reloads, because the list the owner saw is out of date). Saving
 * or adding a provider returns an outcome instead: saved, or the i18n key, or neither when the session ended (401, the
 * sign-in page takes over and says nothing). Adding or deleting a provider reloads the providers and the models, because the
 * models of a provider go with it. A refused provider request (400) is told apart by the field the API names. Discovering
 * gives the providers that are not stored yet and, when the owner asked for it, what became of the one web search (a 409 means
 * another search or a model update runs); importing creates the chosen ones one after the other (switched off, no
 * key), goes on after a refusal of one, stops at a 401 and when the API gives no answer (the rest is reported as skipped, with
 * no request), and reloads the providers and the models once at the end (also when the dialog that asked is gone), if at least
 * one was created.
 * Switching a model on or off by hand (a 404 or 409 reloads the models too) and the model update: one POST that answers when the
 * update is done, so it can take minutes; it is sent once, without a retry and with no timeout of its own, and only one runs at
 * a time (a second call while one runs sends nothing). When the update answered, the models and the log of the updates are
 * loaded again; so they are after every failure except 401 (the session ended) and 409 (an update already runs, nothing
 * changed), because the server may have stored models although the answer never arrived (no answer, 5xx, a proxy timeout).
 * The update of one provider (syncProviderModels, which the provider card starts right after a key was saved) works the same
 * way and shares the one-at-a-time rule, but while an update runs it gives the text "an update already runs" instead of nothing,
 * so the owner learns why the models of the new key did not come.
 * The model fetch after an import runs on its own; why it failed for a provider (the request, or the update skipped it) stays
 * in fetchFailures until a later update reaches the provider, or the provider is saved or deleted.
 * A failure gives the i18n key. The log of the updates loads on its own, when the page asks for it, and its failure does not
 * count as a failure of the three lists. Whether the IT locked the AI providers (a company server) loads on its own as well, when
 * the page asks for it; a failed load counts as not locked in the UI only (the API still refuses every provider change).
 * A change the API refused as "managed elsewhere" (409, a linked app) gives that text instead of the call's own 409 text.
 * managedSource is the source a linked app takes its shared providers from (set by the linked card), null when unknown.
 * sourceCardTitleKey is the title of the card that takes settings over from another app while the page has one (registered by the
 * card with setSourceCard), so the warning of an empty page can name it; null without such a card.
 * Choosing the model of a task (setTaskModel; null = the default model) gives null or the i18n key: 409 "not usable", 404 "this
 * task or model is gone" (both reload the tasks).
 * An error the app handles itself (KC_ERROR_HANDLED_BY_APP) gives no text anywhere: a list shows no load error, a write that
 * answers null or a key completes without an answer, a provider save or add is neither saved nor refused (the dialog stays
 * open), and discover, import and the model update end as at an ended session. A lock answer still switches to the locked state.
 * The API key typed for a provider only passes through saveProvider and addProvider into the request body; it is never
 * stored here.
 * Provided by the page component, so everything ends with the page.
 * @param providers - The AI providers, without keys (only whether a key is stored)
 * @param models - The configured models
 * @param tasks - The tasks the app declared with the model stored for each and the model that answers today; reloaded after every
 * write that can change a model or a provider (setTaskModel, the model writes, the provider writes and the model update)
 * @param syncLog - The newest rows of the log of the model update, newest first
 * @param syncLogLoading - True while the log loads
 * @param syncLogErrorKey - i18n key of the error text of the last load of the log; null when it worked
 * @param syncLogAnswered - True once the log was loaded successfully
 * @param modelSyncRunning - True while a model update runs
 * @param providerSettingsLocked - True when the IT locked the AI providers: they can be read but not added, discovered, changed
 * or deleted; also true once a provider change answered the lock (until the page ends)
 * @param allowKeyOverPlainHttp - The app's switch for a key over plain http to another computer, from the administration
 * answer; null until it answered (the address rule of the forms then stays strict and the readiness does not judge the address)
 * @param fetchFailures - Per provider id the i18n key of why the model fetch after an import failed
 * @param loading - True while any of the three lists loads
 * @param loadErrorKey - i18n key of the first list that failed to load; null when none failed
 * @param defaultModelProblem - Why the default model cannot be used; null when it can or while providers or models are
 * not known (not loaded yet, or their last read failed)
 * @param defaultModelNeeded - False only when tasks are declared that would fall back to the default model and each of them runs
 * on its own model
 * @param defaultModelWarning - defaultModelProblem while the default model is needed; what the page shows as its warning
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { catchError, concatMap, defer, EMPTY, filter, finalize, from, map, Observable, of, takeWhile, tap } from 'rxjs';
import { LlmLimits } from '../shared/llm-limits.constants';
import { errorKeyFor, HttpStatus, injectErrorHandledByApp, LoadedResource, statusOf, WriteResult } from '../../core';
import { defaultModelProblem } from '../shared/default-model-readiness.helper';
import { providerAddRequest } from '../shared/provider-add-request.helper';
import { providerCandidateRequest } from '../shared/provider-candidate-request.helper';
import { providerFieldErrorKey } from '../shared/provider-field-error-key.helper';
import { providerChangedErrorKey } from '../shared/provider-changed-error-key.helper';
import { providerLockErrorKey } from '../shared/provider-lock-error-key.helper';
import { providerUpdateRequest } from '../shared/provider-update-request.helper';
import { AddLlmModelRequest } from '../shared/add-llm-model-request.interface';
import { LlmAdministration } from '../shared/llm-administration.interface';
import { LlmManagedSource } from '../shared/llm-managed-source.interface';
import { managedElsewhereErrorKey } from '../shared/managed-elsewhere-error-key.helper';
import { LlmModel } from '../shared/llm-model.interface';
import { LlmProvider } from '../shared/llm-provider.interface';
import { ModelSyncLogEntry } from '../shared/model-sync-log-entry.interface';
import { ModelSyncResult } from '../shared/model-sync-result.interface';
import { ModelSyncProviderResult } from '../shared/model-sync-provider-result.interface';
import { skippedTextKey } from '../shared/model-sync-text-keys.helper';
import { ProviderCandidate } from '../shared/provider-candidate.interface';
import { ProviderAddForm } from '../shared/provider-add-form.interface';
import { ProviderForm } from '../shared/provider-form.interface';
import { WebSearchAvailability } from '../shared/web-search-availability.type';
import { LlmTask } from '../shared/llm-task.interface';
import { FRESH_SIGN_IN_HEADER } from '../../auth/shared/auth-routes.constants';
import { OWN_PROOF_VALUE } from '../../auth/own-proof/kc-own-proof.constants';
import { DataLlmSettingsService } from '../shared/data-llm-settings.service';
import {
  MODEL_ADD_ERROR_KEYS,
  MODEL_DEFAULT_ERROR_KEYS,
  MODEL_DELETE_ERROR_KEYS,
  MODEL_ENABLED_ERROR_KEYS,
  MODEL_SYNC_ERROR_KEYS,
  PROVIDER_ADD_ERROR_KEYS,
  PROVIDER_DELETE_ERROR_KEYS,
  PROVIDER_DISCOVER_ERROR_KEYS,
  PROVIDER_UPDATE_ERROR_KEYS,
  TASK_MODEL_ERROR_KEYS,
} from '../shared/llm-error-keys.constants';
import { RELOAD_AFTER_STATUSES } from '../shared/reload-after-statuses.constants';
import { CandidateImportResult } from '../shared/candidate-import-result.interface';
import { CandidateImportStatus } from '../shared/candidate-import-status.type';
import { ModelSyncOutcome } from '../shared/model-sync-outcome.interface';
import { ProviderDiscoveryOutcome } from '../shared/provider-discovery-outcome.interface';
import { ProviderSaveOutcome } from '../shared/provider-save-outcome.interface';

const NO_WEB_SEARCH: WebSearchAvailability = 'NotAvailable';
const PARTLY_TESTED = 'TestLimitReached';

const fetchFailureKey = (provider: ModelSyncProviderResult): string | null =>
  provider.skipped === null || provider.skipped === PARTLY_TESTED ? null : skippedTextKey(provider.skipped);

const isOwnProofRefusal = (error: unknown): boolean =>
  error instanceof HttpErrorResponse && error.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PROOF_VALUE;

const outcomeOf = (result: WriteResult): ProviderSaveOutcome =>
  result.sessionEnded || result.handledByApp === true
    ? { saved: false, errorKey: null }
    : { saved: result.errorKey === null, errorKey: result.errorKey };

const isSwitchedOnAtImport = (candidates: readonly ProviderCandidate[], providerId: string): boolean =>
  candidates.some((candidate) => candidate.providerId === providerId && providerCandidateRequest(candidate).isEnabled);

const importResultOf = (candidate: ProviderCandidate, status: CandidateImportStatus): CandidateImportResult => ({
  providerId: candidate.providerId,
  providerName: candidate.providerName,
  status,
  errorKey: null,
  sessionEnded: false,
  apiUnreachable: false,
});

@Injectable()
export class LlmSettingsPageService {
  private readonly llm = inject(DataLlmSettingsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly providerList = new LoadedResource<readonly LlmProvider[]>(() => this.llm.providers(), [], this.destroyRef);
  private readonly modelList = new LoadedResource<readonly LlmModel[]>(() => this.llm.models(), [], this.destroyRef);
  private readonly taskList = new LoadedResource<readonly LlmTask[]>(() => this.llm.tasks(), [], this.destroyRef);
  private readonly syncLogList = new LoadedResource<readonly ModelSyncLogEntry[]>(
    () => this.llm.syncLog(LlmLimits.SYNC_LOG_LIMIT),
    [],
    this.destroyRef,
  );
  private readonly administrationValue = new LoadedResource<LlmAdministration | null>(
    () => this.llm.administration(),
    null,
    this.destroyRef,
  );
  private readonly syncRunning = signal(false);
  private readonly lockAnswered = signal(false);
  private readonly linkedSource = signal<LlmManagedSource | null>(null);

  private readonly sourceCardTitleKey = signal<string | null>(null);

  private readonly failedFetches = signal<ReadonlyMap<string, string>>(new Map());

  readonly fetchFailures = this.failedFetches.asReadonly();
  readonly managedSource = this.linkedSource.asReadonly();

  readonly providers = this.providerList.value;
  readonly models = this.modelList.value;
  readonly tasks = this.taskList.value;
  readonly syncLog = this.syncLogList.value;
  readonly syncLogLoading = this.syncLogList.loading;
  readonly syncLogErrorKey = this.syncLogList.errorKey;
  readonly syncLogAnswered = this.syncLogList.answered;
  readonly modelSyncRunning = this.syncRunning.asReadonly();
  readonly allowKeyOverPlainHttp = computed<boolean | null>(() => {
    const administration = this.administrationValue.value();
    return administration === null ? null : administration.allowKeyOverPlainHttp === true;
  });
  readonly providerSettingsLocked = computed(
    () => this.lockAnswered() || this.administrationValue.value()?.providerSettingsLocked === true,
  );
  readonly proofPerChange = computed(() => this.administrationValue.value()?.proofPerChange === true);
  readonly administrationLoading = computed(() => this.administrationValue.loading());
  readonly loading = computed(() => this.providerList.loading() || this.modelList.loading() || this.taskList.loading());
  readonly loadErrorKey = computed(
    () => this.providerList.errorKey() ?? this.modelList.errorKey() ?? this.taskList.errorKey(),
  );
  readonly defaultModelProblem = computed(() => {
    const known =
      this.providerList.answered() && this.modelList.answered() && this.providerList.errorKey() === null && this.modelList.errorKey() === null;
    return known
      ? defaultModelProblem(this.providers(), this.models(), this.allowKeyOverPlainHttp(), this.sourceCardTitleKey())
      : null;
  });
  readonly defaultModelNeeded = computed(() => {
    const fallingBack = this.tasks().filter((task) => task.fallbackToDefault !== false);
    return fallingBack.length === 0 || fallingBack.some((task) => task.modelId === null || task.modelId !== task.effectiveModelId);
  });
  readonly defaultModelWarning = computed(() => (this.defaultModelNeeded() ? this.defaultModelProblem() : null));

  setManagedSource(source: LlmManagedSource | null): void {
    this.linkedSource.set(source);
  }

  setSourceCard(titleKey: string | null): void {
    this.sourceCardTitleKey.set(titleKey);
  }

  load(): void {
    this.providerList.load();
    this.modelList.load();
    this.taskList.load();
  }

  loadTasks(): void {
    this.taskList.load();
  }

  loadSyncLog(): void {
    this.syncLogList.load();
  }

  loadAdministration(): void {
    this.administrationValue.load();
  }

  saveProvider(provider: LlmProvider, form: ProviderForm): Observable<ProviderSaveOutcome> {
    return this.attemptRefined(
      this.llm.updateProvider(
        provider.providerId,
        providerUpdateRequest(provider, form),
        this.proofPerChange() && provider.hasApiKey && (form.clearApiKey || !form.requiresApiKey),
      ),
      PROVIDER_UPDATE_ERROR_KEYS,
      () => this.reloadProvidersAndModels(),
    ).pipe(
      map(outcomeOf),
      tap((outcome) => (outcome.saved ? this.setFetchFailure(provider.providerId, null) : undefined)),
    );
  }

  switchProviderOff(providerId: string): Observable<ProviderSaveOutcome> {
    return this.attemptRefined(this.llm.switchProviderOff(providerId), PROVIDER_UPDATE_ERROR_KEYS, () => this.reloadProvidersAndModels()).pipe(map(outcomeOf));
  }

  addProvider(form: ProviderAddForm): Observable<ProviderSaveOutcome> {
    return this.attemptRefined(
      this.llm.addProvider(providerAddRequest(form)),
      PROVIDER_ADD_ERROR_KEYS,
      () => this.reloadProvidersAndModels(),
    ).pipe(map(outcomeOf));
  }

  discoverProviders(webSearch = false): Observable<ProviderDiscoveryOutcome> {
    return this.llm.discoverProviders(webSearch).pipe(
      map((discovery): ProviderDiscoveryOutcome => ({ ...discovery, errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        const lockKey = this.lockErrorKey(error, status);
        const sessionEnded = status === HttpStatus.UNAUTHORIZED || this.handledByApp(error);
        return of<ProviderDiscoveryOutcome>({
          candidates: [],
          webSearch: NO_WEB_SEARCH,
          errorKey: sessionEnded ? null : (lockKey ?? errorKeyFor(status, PROVIDER_DISCOVER_ERROR_KEYS)),
          sessionEnded,
        });
      }),
    );
  }

  importProviders(candidates: readonly ProviderCandidate[]): Observable<CandidateImportResult> {
    return defer(() => {
      let created = 0;
      const readyIds: string[] = [];
      let sessionEnded = false;
      let apiUnreachable = false;
      let proofRefused = false;
      return from(candidates).pipe(
        concatMap((candidate) => {
          if (proofRefused) return of(importResultOf(candidate, 'unproven'));
          return apiUnreachable ? of(importResultOf(candidate, 'skipped')) : this.importProvider(candidate);
        }),
        tap((result) => {
          if (result.status === 'created') {
            created += 1;
            if (isSwitchedOnAtImport(candidates, result.providerId)) readyIds.push(result.providerId);
          }
          if (result.apiUnreachable) apiUnreachable = true;
          if (result.proofRefused) proofRefused = true;
          if (result.sessionEnded) sessionEnded = true;
        }),
        takeWhile((result) => !result.sessionEnded && !result.freshSignInRequired, true),
        tap({ complete: () => (sessionEnded ? undefined : this.fetchModels(readyIds)) }),
        finalize(() => {
          if (created > 0) this.reloadProvidersAndModels();
        }),
      );
    });
  }

  deleteProvider(providerId: string, askedAs?: string): Observable<string | null> {
    return this.write(this.llm.deleteProvider(providerId, askedAs), PROVIDER_DELETE_ERROR_KEYS, () => this.reloadProvidersAndModels()).pipe(
      tap((key) => (key === null ? this.setFetchFailure(providerId, null) : undefined)),
    );
  }

  addModel(request: AddLlmModelRequest): Observable<string | null> {
    return this.write(this.llm.addModel(request), MODEL_ADD_ERROR_KEYS, () => this.reloadModels());
  }

  setDefaultModel(modelId: string): Observable<string | null> {
    return this.write(this.llm.setDefaultModel(modelId), MODEL_DEFAULT_ERROR_KEYS, () => this.reloadModels());
  }

  deleteModel(modelId: string): Observable<string | null> {
    return this.write(this.llm.deleteModel(modelId), MODEL_DELETE_ERROR_KEYS, () => this.reloadModels());
  }

  setModelEnabled(modelId: string, isEnabled: boolean): Observable<string | null> {
    return this.write(this.llm.setModelEnabled(modelId, isEnabled), MODEL_ENABLED_ERROR_KEYS, () => this.reloadModels());
  }

  syncModels(): Observable<ModelSyncOutcome> {
    return defer(() => (this.syncRunning() ? EMPTY : this.runSync(this.llm.syncModels())));
  }

  syncProviderModels(providerId: string): Observable<ModelSyncOutcome> {
    return defer(() =>
      this.syncRunning()
        ? of<ModelSyncOutcome>({ result: null, errorKey: errorKeyFor(HttpStatus.CONFLICT, MODEL_SYNC_ERROR_KEYS), sessionEnded: false })
        : this.runSync(this.llm.syncProviderModels(providerId)),
    );
  }

  setTaskModel(taskKey: string, modelId: string | null): Observable<string | null> {
    return this.write(this.llm.setTaskModel(taskKey, modelId), TASK_MODEL_ERROR_KEYS, () => this.taskList.load());
  }

  private runSync(call: Observable<ModelSyncResult>): Observable<ModelSyncOutcome> {
    return defer(() => {
      this.syncRunning.set(true);
      return call.pipe(
        tap((result) => {
          result.providers
            .filter((provider) => fetchFailureKey(provider) === null)
            .forEach((provider) => this.setFetchFailure(provider.providerId, null));
          this.reloadModelsAndSyncLog();
        }),
        map((result): ModelSyncOutcome => ({ result, errorKey: null, sessionEnded: false })),
        catchError((error: unknown) => {
          const status = statusOf(error);
          const sessionEnded = status === HttpStatus.UNAUTHORIZED || this.handledByApp(error);
          if (!sessionEnded && status !== HttpStatus.CONFLICT) this.reloadModelsAndSyncLog();
          return of<ModelSyncOutcome>({
            result: null,
            errorKey: sessionEnded ? null : (this.lockErrorKey(error, status) ?? errorKeyFor(status, MODEL_SYNC_ERROR_KEYS)),
            sessionEnded,
          });
        }),
        finalize(() => this.syncRunning.set(false)),
      );
    });
  }

  private reloadModelsAndSyncLog(): void {
    this.reloadModels();
    this.syncLogList.load();
  }

  private reloadProvidersAndModels(): void {
    this.providerList.load();
    this.reloadModels();
  }

  private reloadModels(): void {
    this.modelList.load();
    this.taskList.load();
  }

  private fetchModels(providerIds: readonly string[]): void {
    from(providerIds)
      .pipe(concatMap((providerId) => this.syncProviderModels(providerId).pipe(map((outcome) => ({ providerId, outcome })))))
      .subscribe(({ providerId, outcome }) => {
        if (outcome.sessionEnded) return;
        const skipped = outcome.result?.providers.find((provider) => provider.providerId === providerId);
        this.setFetchFailure(providerId, outcome.errorKey ?? (skipped ? fetchFailureKey(skipped) : null));
      });
  }

  private setFetchFailure(providerId: string, reasonKey: string | null): void {
    this.failedFetches.update((failures) => {
      const next = new Map(failures);
      if (reasonKey === null) next.delete(providerId);
      else next.set(providerId, reasonKey);
      return next;
    });
  }

  private importProvider(candidate: ProviderCandidate): Observable<CandidateImportResult> {
    return this.llm.addProvider(providerCandidateRequest(candidate)).pipe(
      map(() => importResultOf(candidate, 'created')),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (status === HttpStatus.CONFLICT && this.lockErrorKey(error, status) === null) return of(importResultOf(candidate, 'exists'));
        const errorKey = this.refinedErrorKey(error, status, PROVIDER_ADD_ERROR_KEYS);
        const sessionEnded = status === HttpStatus.UNAUTHORIZED || this.handledByApp(error);
        return of<CandidateImportResult>({
          ...importResultOf(candidate, 'failed'),
          errorKey: sessionEnded ? null : errorKey,
          sessionEnded,
          apiUnreachable: status === HttpStatus.UNREACHABLE,
          ...(isOwnProofRefusal(error) ? { proofRefused: true } : {}),
          ...(errorKey === AuthErrorKeys.FRESH_SIGN_IN ? { freshSignInRequired: true } : {}),
        });
      }),
    );
  }

  private lockErrorKey(error: unknown, status: number): string | null {
    const failure = authFailure(error);
    const { errorKey } = failure;
    if (failure.freshSignInRequired || errorKey === AuthErrorKeys.PROOF_NEEDED || errorKey === AuthErrorKeys.NOT_FROM_HERE || errorKey === AuthErrorKeys.HOUSE_UNREACHABLE || errorKey === AuthErrorKeys.OWN_PAGE) return errorKey;
    const body: unknown = error instanceof HttpErrorResponse ? error.error : null;
    const key = providerLockErrorKey(status, body);
    if (key === null) return managedElsewhereErrorKey(status, body);
    this.lockAnswered.set(true);
    return key;
  }

  private refinedErrorKey(error: unknown, status: number, errorKeys: Readonly<Partial<Record<number, string>>>): string {
    const field = status === HttpStatus.BAD_REQUEST && error instanceof HttpErrorResponse ? providerFieldErrorKey(error.error) : null;
    const changed = error instanceof HttpErrorResponse ? providerChangedErrorKey(status, error.error) : null;
    return field ?? changed ?? this.lockErrorKey(error, status) ?? errorKeyFor(status, errorKeys);
  }

  private write(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<string | null> {
    return this.attempt(call, errorKeys, reload).pipe(
      filter((result) => result.handledByApp !== true),
      map((result) => result.errorKey),
    );
  }

  private attempt(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<WriteResult> {
    return this.attemptWith(call, reload, (error, status) => this.lockErrorKey(error, status) ?? errorKeyFor(status, errorKeys));
  }

  private attemptRefined(
    call: Observable<void>,
    errorKeys: Readonly<Partial<Record<number, string>>>,
    reload: () => void,
  ): Observable<WriteResult> {
    return this.attemptWith(call, reload, (error, status) => this.refinedErrorKey(error, status, errorKeys));
  }

  private attemptWith(
    call: Observable<void>,
    reload: () => void,
    errorKeyOf: (error: unknown, status: number) => string,
  ): Observable<WriteResult> {
    return call.pipe(
      tap(() => reload()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        if (RELOAD_AFTER_STATUSES.includes(status)) {
          reload();
        }
        const errorKey = errorKeyOf(error, status);
        if (this.handledByApp(error)) return of<WriteResult>({ errorKey: null, sessionEnded: false, handledByApp: true });
        return of<WriteResult>({ errorKey, sessionEnded: status === HttpStatus.UNAUTHORIZED });
      }),
    );
  }
}
