// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { McpWriteResult } from '../shared/mcp-write-result.interface';
import { McpTokenPageService } from './mcp-token-page.service';

describe('McpTokenPageService with the own proof', () => {
  it.each([403, 409])('says that a proof is needed (%i)', (status) => {
    TestBed.configureTestingModule({ providers: [McpTokenPageService, provideHttpClient(), provideHttpClientTesting()] });
    let result: McpWriteResult | undefined;
    TestBed.inject(McpTokenPageService)
      .createToken('laptop', null)
      .subscribe((value) => (result = value));

    TestBed.inject(HttpTestingController)
      .expectOne('/api/mcp/tokens')
      .flush(null, { status, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });

    expect(result?.errorKey).toBe('auth.proof.needed');
  });
});
