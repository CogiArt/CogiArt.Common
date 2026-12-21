// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom, of, throwError } from 'rxjs';
import { errorKeyOfLoad, toLoadAnswer } from './load-answer.helper';

describe('load answers', () => {
  it('turns a value into an answer and a failure into its status', async () => {
    expect(await firstValueFrom(toLoadAnswer(of(3)))).toEqual({ ok: true, value: 3 });
    expect(await firstValueFrom(toLoadAnswer(throwError(() => new HttpErrorResponse({ status: 503 }))))).toEqual({ ok: false, status: 503 });
    expect(await firstValueFrom(toLoadAnswer(throwError(() => new Error('offline'))))).toEqual({ ok: false, status: 0 });
  });

  it('gives no key for a value or a 401, else the key of the failure', () => {
    expect(errorKeyOfLoad({ ok: true, value: 1 })).toBeNull();
    expect(errorKeyOfLoad({ ok: false, status: 401 })).toBeNull();
    expect(errorKeyOfLoad({ ok: false, status: 0 })).toBe('errors.unreachable');
    expect(errorKeyOfLoad({ ok: false, status: 500 })).toBe('errors.generic');
  });
});
