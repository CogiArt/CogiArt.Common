// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KcWindowStep } from '../../auth/own-proof/kc-window-step.service';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcRetentionWindowStepComponent } from './kc-retention-window-step.component';

const URL = '/api/conversation-retention';

describe('KcRetentionWindowStepComponent', () => {
  let http: HttpTestingController;
  let ended: boolean[];
  let host: HTMLElement;

  const view = (days: number | null = 92, proofPerChange = true) => ({ days, choices: [5, 30, 92, 180, 365], pendingDays: null, pendingFromUtc: null, proofPerChange });
  const open = async (reference: string, current: object = view()) => {
    TestBed.configureTestingModule({
      imports: [KcRetentionWindowStepComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({}), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(KcRetentionWindowStepComponent);
    ended = [];
    fixture.componentInstance.stepEnded.subscribe((made) => ended.push(made));
    fixture.componentRef.setInput('reference', reference);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    for (const read of http.match({ method: 'GET', url: URL })) read.flush(current);
    await settle(fixture);
    return fixture;
  };

  afterEach(() => http.verify());

  it('sends the chosen days with the window step held, so the server asks for the proof, and ends once it is made', async () => {
    const fixture = await open('30');
    const step = TestBed.inject(KcWindowStep);
    expect(step.current()).toMatchObject({ method: 'PUT', path: '/conversation-retention', action: { target: '30' } });

    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({ days: 30 });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);

    expect(ended).toEqual([true]);
    expect(step.current()).toBeNull();
  });

  it('ends without an error when the proof is given up', async () => {
    const fixture = await open('5');

    http.expectOne(URL).flush('', { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await settle(fixture);

    expect(ended).toEqual([false]);
  });

  it('says that it failed otherwise and leaves the window to the owner', async () => {
    const fixture = await open('5');

    http.expectOne(URL).flush('', { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(ended).toEqual([]);
    expect(textOf(host)).not.toBe('');
  });

  it.each(['92', '365'])('only says that there is nothing to do for %s days, which is not shorter than the time in force', async (reference) => {
    const fixture = await open(reference);

    http.expectNone({ method: 'PUT', url: URL });
    expect(TestBed.inject(KcWindowStep).current()).toBeNull();
    expect(textOf(host)).toContain('nothing to do');
    host.querySelector<HTMLButtonElement>('button')!.click();
    await settle(fixture);
    expect(ended).toEqual([false]);
  });

  it('writes nothing where a change takes no proof of its own', async () => {
    await open('30', view(92, false));

    http.expectNone({ method: 'PUT', url: URL });
    expect(textOf(host)).not.toBe('');
  });

  it('sends nothing for a reference that names no days', async () => {
    await open('all');

    expect(textOf(host)).not.toBe('');
  });
});
