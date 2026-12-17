// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, Observable, throwError } from 'rxjs';
import { injectErrorHandledByApp } from './kc-error-handled-by-app';
import { errorKeyOfLoad, toLoadAnswer } from './load-answer.helper';
import { LoadedResource } from './loaded-resource';
import { provideKlacksCommon } from './provide-klacks-common';

const RECOVERY = new HttpErrorResponse({ status: 403, error: { title: 'appRecovery' } });
const OTHER = new HttpErrorResponse({ status: 403 });
const handledByApp = (error: HttpErrorResponse): boolean =>
  (error.error as { title?: string } | null)?.title === 'appRecovery';

describe('KC_ERROR_HANDLED_BY_APP', () => {
  afterEach(() => TestBed.resetTestingModule());

  const configure = (withPredicate: boolean): void => {
    TestBed.configureTestingModule({
      providers: [
        provideKlacksCommon({
          storagePrefix: 'test.',
          appName: 'TestApp',
          supportedLanguages: ['de', 'en'],
          notifier: { error: () => undefined },
          ...(withPredicate ? { errorHandledByApp: handledByApp } : {}),
        }),
      ],
    });
  };
  const check = (): ((error: unknown) => boolean) => TestBed.runInInjectionContext(() => injectErrorHandledByApp());

  it('handles nothing by default', () => {
    configure(false);

    expect(check()(RECOVERY)).toBe(false);
  });

  it('asks the app predicate given to provideKlacksCommon, only for an HttpErrorResponse', () => {
    configure(true);

    expect(check()(RECOVERY)).toBe(true);
    expect(check()(OTHER)).toBe(false);
    expect(check()(new Error('offline'))).toBe(false);
  });

  it('marks a load failure the app handles, which then gives no text', async () => {
    const answer = await firstValueFrom(toLoadAnswer(throwError(() => RECOVERY), () => true));

    expect(answer).toEqual({ ok: false, status: 403, handledByApp: true });
    expect(errorKeyOfLoad(answer)).toBeNull();
  });

  it('shows no text in a LoadedResource for a failure the app handles, and the text for any other', () => {
    configure(true);
    const answers: Observable<number>[] = [throwError(() => RECOVERY), throwError(() => OTHER)];
    const resource = TestBed.runInInjectionContext(
      () => new LoadedResource<number>(() => answers.shift() as Observable<number>, 0, TestBed.inject(DestroyRef)),
    );

    resource.load();
    expect(resource.errorKey()).toBeNull();

    resource.load();
    expect(resource.errorKey()).toBe('errors.generic');
  });
});
