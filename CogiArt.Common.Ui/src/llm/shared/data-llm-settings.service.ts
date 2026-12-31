// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the AI providers, models and tasks below the app's API base (KC_API_BASE), through the app's HttpClient: list the providers (a provider without apiVersion or priority, as an older API
 * lists it, gets null and the default priority), add, update and delete a provider (the key is write-only: it goes to the
 * server and never comes back), discover the providers that are not stored yet (the plain call sends no body and only reads the
 * catalog; with webSearch it sends { webSearch: true } and the API also runs one web search, which can take up to a minute; an
 * answer without candidates is an empty list), list the models, add a model, choose the default model, delete a model, switch a model on or off by hand, run the
 * model update (one POST without a body and without a retry; it answers when the update is done, which can take minutes) and
 * read the log of the model update, read whether the IT locked the providers, list the tasks the app declared with their models,
 * and choose the model of one task (PUT with { modelId }, null for the default model), and read today's count of the model calls.
 * @param taskKey - The key of a declared task
 * @param modelId - The model id for the task, or null for the default model
 */
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { ownProofContext, ownProofTarget } from '../../auth/own-proof/kc-own-proof-context.helper';
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { AddLlmModelRequest } from './add-llm-model-request.interface';
import { AddLlmProviderRequest } from './add-llm-provider-request.interface';
import { LlmDailyUsage } from './llm-daily-usage.interface';
import { LlmAdministration } from './llm-administration.interface';
import { LlmModel } from './llm-model.interface';
import { LlmProvider } from './llm-provider.interface';
import { LlmProviderWire } from './llm-provider-wire.interface';
import {
  LLM_SYNC_LOG_LIMIT_PARAMETER,
  llmModelDefaultRoute,
  llmModelEnabledRoute,
  llmModelRoute,
  llmProviderModelsSyncRoute,
  llmProviderRoute,
  LlmRoutes,
  llmTaskRoute,
} from './llm-routes.constants';
import { LlmTask } from './llm-task.interface';
import { ModelSyncLogEntry } from './model-sync-log-entry.interface';
import { ModelSyncResult } from './model-sync-result.interface';
import { normalizeProvider } from './normalize-provider.helper';
import { normalizeProviderDiscovery } from './normalize-provider-discovery.helper';
import { ProviderDiscoverRequest } from './provider-discover-request.interface';
import { ProviderDiscovery } from './provider-discovery.interface';
import { ProviderDiscoveryWire } from './provider-discovery-wire.interface';
import { SetLlmTaskModelRequest } from './set-llm-task-model-request.interface';
import { SetModelEnabledRequest } from './set-model-enabled-request.interface';
import { UpdateLlmProviderRequest } from './update-llm-provider-request.interface';

const APPS_LOSE_IT_KEY = 'ai-settings.provider.apps-lose-it';

@Injectable({ providedIn: 'root' })
export class DataLlmSettingsService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  providers(): Observable<readonly LlmProvider[]> {
    return this.http.get<readonly LlmProviderWire[]>(this.url(LlmRoutes.PROVIDERS)).pipe(map((list) => list.map(normalizeProvider)));
  }

  administration(): Observable<LlmAdministration> {
    return this.http.get<LlmAdministration>(this.url(LlmRoutes.ADMINISTRATION));
  }

  addProvider(body: AddLlmProviderRequest): Observable<void> {
    return this.http.post<void>(this.url(LlmRoutes.PROVIDERS), body, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.providerAdd, ownProofTarget(body.providerName, body.baseUrl)) });
  }

  /** `removesSharedKey` is true where the change takes away a key the other apps use; the proof dialog then says so. */
  updateProvider(providerId: string, body: UpdateLlmProviderRequest, removesSharedKey = false): Observable<void> {
    const context = ownProofContext(KC_OWN_PROOF_ACTIONS.providerUpdate, ownProofTarget(body.providerName ?? providerId, body.baseUrl), removesSharedKey ? [APPS_LOSE_IT_KEY] : []);
    return this.http.put<void>(this.url(llmProviderRoute(providerId)), body, { context });
  }

  /** The switch alone, with no other field: it takes no proof, and the house takes it from its frame. */
  switchProviderOff(providerId: string): Observable<void> {
    return this.http.put<void>(this.url(llmProviderRoute(providerId)), { isEnabled: false });
  }

  /** `askedAs` is the provider's name where the proof dialog is the only question, so it also says what goes with it. */
  deleteProvider(providerId: string, askedAs?: string): Observable<void> {
    const context = ownProofContext(KC_OWN_PROOF_ACTIONS.providerDelete, askedAs ?? providerId, askedAs === undefined ? [] : ['ai-settings.provider.delete-with-models', APPS_LOSE_IT_KEY]);
    return this.http.delete<void>(this.url(llmProviderRoute(providerId)), { context });
  }

  discoverProviders(webSearch = false): Observable<ProviderDiscovery> {
    const body: ProviderDiscoverRequest | null = webSearch ? { webSearch: true } : null;
    return this.http.post<ProviderDiscoveryWire | null>(this.url(LlmRoutes.PROVIDERS_DISCOVER), body).pipe(map(normalizeProviderDiscovery));
  }

  usageToday(): Observable<LlmDailyUsage> {
    return this.http.get<LlmDailyUsage>(this.url(LlmRoutes.USAGE_TODAY));
  }

  models(): Observable<readonly LlmModel[]> {
    return this.http.get<readonly LlmModel[]>(this.url(LlmRoutes.MODELS));
  }

  addModel(body: AddLlmModelRequest): Observable<void> {
    return this.http.post<void>(this.url(LlmRoutes.MODELS), body);
  }

  setDefaultModel(modelId: string): Observable<void> {
    return this.http.put<void>(this.url(llmModelDefaultRoute(modelId)), null);
  }

  deleteModel(modelId: string): Observable<void> {
    return this.http.delete<void>(this.url(llmModelRoute(modelId)), { context: ownProofContext(KC_OWN_PROOF_ACTIONS.modelDelete, modelId) });
  }

  setModelEnabled(modelId: string, isEnabled: boolean): Observable<void> {
    const body: SetModelEnabledRequest = { isEnabled };
    return this.http.put<void>(this.url(llmModelEnabledRoute(modelId)), body);
  }

  syncModels(): Observable<ModelSyncResult> {
    return this.http.post<ModelSyncResult>(this.url(LlmRoutes.MODELS_SYNC), null);
  }

  syncProviderModels(providerId: string): Observable<ModelSyncResult> {
    return this.http.post<ModelSyncResult>(this.url(llmProviderModelsSyncRoute(providerId)), null);
  }

  syncLog(limit: number): Observable<readonly ModelSyncLogEntry[]> {
    return this.http.get<readonly ModelSyncLogEntry[]>(this.url(LlmRoutes.MODELS_SYNC_LOG), { params: new HttpParams().set(LLM_SYNC_LOG_LIMIT_PARAMETER, limit) });
  }

  tasks(): Observable<readonly LlmTask[]> {
    return this.http.get<readonly LlmTask[]>(this.url(LlmRoutes.TASKS));
  }

  setTaskModel(taskKey: string, modelId: string | null): Observable<void> {
    const body: SetLlmTaskModelRequest = { modelId };
    return this.http.put<void>(this.url(llmTaskRoute(taskKey)), body);
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
