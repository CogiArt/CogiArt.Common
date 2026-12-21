// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, HttpErrorResponse, HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, Observable, throwError } from 'rxjs';
import { PreferenceSyncService } from '../appearance';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { KC_NOTIFIER } from './kc-tokens';
import { injectErrorHandledByApp } from './kc-error-handled-by-app';
import { errorKeyOfLoad, toLoadAnswer } from './load-answer.helper';
import { LoadedResource } from './loaded-resource';
import { provideCogiArtCommon } from './provide-cogiart-common';

const RECOVERY = new HttpErrorResponse({ status: 403, error: { title: 'appRecovery' } });
const OTHER = new HttpErrorResponse({ status: 403 });
const handledByApp = (error: unknown): boolean =>
  error instanceof HttpErrorResponse && (error.error as { title?: string } | null)?.title === 'appRecovery';

class RecoveryRequiredError extends Error {}

const recoveryInterceptor: HttpInterceptorFn = () => throwError(() => new RecoveryRequiredError('the app asks for its recovery'));
const handlesRecovery = (error: unknown): boolean => error instanceof RecoveryRequiredError;

describe('KC_ERROR_HANDLED_BY_APP', () => {
  afterEach(() => TestBed.resetTestingModule());

  const configure = (withPredicate: boolean): void => {
    TestBed.configureTestingModule({
      providers: [
        provideCogiArtCommon({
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

  it('asks the app predicate given to provideCogiArtCommon; a predicate that checks for an HttpErrorResponse keeps working', () => {
    configure(true);

    expect(check()(RECOVERY)).toBe(true);
    expect(check()(OTHER)).toBe(false);
    expect(check()(new Error('offline'))).toBe(false);
  });

  it('passes the raw error, so the app can mark its own error types as handled', () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig({ errorHandledByApp: handlesRecovery })] });

    expect(check()(new RecoveryRequiredError('recovery'))).toBe(true);
    expect(check()(new Error('offline'))).toBe(false);
    expect(check()(OTHER)).toBe(false);
  });

  describe('with an own error type thrown by the interceptor of the app', () => {
    beforeEach(() => {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(withInterceptors([recoveryInterceptor])),
          kcTestConfig({ errorHandledByApp: handlesRecovery }),
          kcTestTranslation(),
        ],
      });
    });

    it('shows no text in a LoadedResource', () => {
      const http = TestBed.inject(HttpClient);
      const resource = TestBed.runInInjectionContext(
        () => new LoadedResource<number>(() => http.get<number>('/api/value'), 0, TestBed.inject(DestroyRef)),
      );

      resource.load();

      expect(resource.errorKey()).toBeNull();
    });

    it('shows no toast for a failed load of the preferences', () => {
      TestBed.inject(PreferenceSyncService).load();

      expect(TestBed.inject(KC_NOTIFIER).error).not.toHaveBeenCalled();
    });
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
