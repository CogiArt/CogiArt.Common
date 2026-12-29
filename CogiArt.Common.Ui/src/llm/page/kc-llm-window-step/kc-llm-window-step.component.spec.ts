// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { KC_LLM_HOOKS } from '../../../core';
import { settle } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { providerOf } from '../../../testing/llm-settings.testing';
import { KcLlmProviderEditDialogComponent } from '../../providers/provider-edit-dialog/provider-edit-dialog.component';
import { KcLlmWindowStepKind } from '../../shared/llm-window-step.type';
import { KcWindowStep } from '../../../auth/own-proof/kc-window-step.service';
import { KcLlmWindowStepComponent } from './kc-llm-window-step.component';

describe('KcLlmWindowStepComponent', () => {
  let fixture: ComponentFixture<KcLlmWindowStepComponent>;
  let http: HttpTestingController;
  let ended: boolean[];
  let result: { resolve: (value: unknown) => void; reject: () => void };
  let modalOpen: ReturnType<typeof vi.spyOn>;

  const open = async (kind: KcLlmWindowStepKind, reference: string, proofPerChange = false): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLlmWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestTranslation(), { provide: KC_LLM_HOOKS, useValue: { afterAiStep: () => undefined } }, kcTestConfig()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const answer = new Promise<unknown>((resolve, reject) => (result = { resolve, reject }));
    modalOpen = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({ componentInstance: { configure: vi.fn() }, result: answer, dismiss: vi.fn() } as unknown as NgbModalRef);
    ended = [];
    fixture = TestBed.createComponent(KcLlmWindowStepComponent);
    fixture.componentRef.setInput('kind', kind);
    fixture.componentRef.setInput('reference', reference);
    fixture.componentInstance.stepEnded.subscribe((done) => ended.push(done));
    await settle(fixture);
    http.expectOne('/api/llm/providers').flush([providerOf({ providerId: 'other', providerName: 'Other' })]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/llm/tasks').flush([]);
    http.expectOne('/api/llm/administration').flush({ providerSettingsLocked: false, proofPerChange });
    await settle(fixture);
  };

  it('opens the edit dialog of the named provider at once and says when it was given up', async () => {
    await open('provider-edit', 'other');

    expect(modalOpen.mock.calls[0][0]).toBe(KcLlmProviderEditDialogComponent);
    result.reject();
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('says that something was saved once a key is, before its result is closed, and not when the dialog is given up', async () => {
    await open('provider-edit', 'other');
    let saved = 0;
    fixture.componentInstance.saved.subscribe(() => saved++);

    result.resolve({ keySavedFor: 'other' });
    await settle(fixture);

    expect(saved).toBe(1);
    expect(ended).toEqual([]);
    http.expectOne({ method: 'POST', url: '/api/llm/providers/other/models/sync' }).flush(null, { status: 500, statusText: 'no' });
    await settle(fixture);
    http.match(() => true).forEach((request) => request.flush([]));
  });

  it('deletes the named provider after the question and says it is done', async () => {
    await open('provider-delete', 'other');

    result.resolve(true);
    await settle(fixture);
    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);

    expect(ended).toEqual([true]);
  });

  it('deletes without a question of its own where the removal takes its own proof', async () => {
    await open('provider-delete', 'other', true);

    expect(modalOpen).not.toHaveBeenCalled();
    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);

    expect(ended).toEqual([true]);
  });

  it('counts a removal whose proof was given up as given up', async () => {
    await open('provider-delete', 'other', true);

    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('sends the update of the model lists with the step held, and counts a given-up proof as given up', async () => {
    await open('model-sync', 'new', true);

    expect(TestBed.inject(KcWindowStep).current()?.action.text).toBe('ai-settings.model.step-sync');
    expect(modalOpen).not.toHaveBeenCalled();
    http.expectOne({ method: 'POST', url: '/api/llm/models/sync' }).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
    expect(TestBed.inject(KcWindowStep).current()).toBeNull();
  });

  it('holds the step for the model that is added, so that it takes the proof', async () => {
    await open('model-add', 'new');

    expect(TestBed.inject(KcWindowStep).current()).toMatchObject({ method: 'POST', path: '/llm/models' });
  });

  it('changes nothing where no change takes a proof of its own', async () => {
    await open('model-sync', 'new');

    http.expectNone('/api/llm/models/sync');
    expect((fixture.nativeElement as HTMLElement).querySelector('.alert-danger')).not.toBeNull();
  });

  it('opens nothing for a provider the server does not know', async () => {
    await open('provider-edit', 'unknown');

    expect(modalOpen).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector('.alert-danger')).not.toBeNull();
  });
});
