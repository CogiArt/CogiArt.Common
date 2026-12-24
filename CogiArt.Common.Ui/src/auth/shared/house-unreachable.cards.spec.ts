// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable } from 'rxjs';
import { DevicePageService } from '../../devices/card/device-page.service';
import { LlmSettingsPageService } from '../../llm/page/llm-settings-page.service';
import { McpClientPageService } from '../../mcp-client/connections/mcp-client-page.service';
import { McpTokenPageService } from '../../mcp/token-card/mcp-token-page.service';
import { kcTestConfig } from '../../testing/kc-test-config.testing';

interface Case {
  readonly name: string;
  readonly service: Type<unknown>;
  call(service: never): Observable<unknown>;
}

const CASES: readonly Case[] = [
  { name: 'devices', service: DevicePageService, call: (service: DevicePageService) => service.revoke('1') },
  { name: 'access tokens', service: McpTokenPageService, call: (service: McpTokenPageService) => service.createToken('laptop', null) },
  { name: 'tool connections', service: McpClientPageService, call: (service: McpClientPageService) => service.remove('1') },
  { name: 'AI models', service: LlmSettingsPageService, call: (service: LlmSettingsPageService) => service.deleteModel('1') },
];

describe('cards while the house cannot be asked', () => {
  afterEach(() => TestBed.resetTestingModule());

  it.each(CASES)('say so: $name', ({ service, call }) => {
    TestBed.configureTestingModule({ providers: [service, provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    let said: unknown;
    call(TestBed.inject(service) as never).subscribe((value) => (said = value));

    const requests = TestBed.inject(HttpTestingController).match((request) => request.method !== 'GET');
    requests[0].flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'house-unreachable' } });

    expect(typeof said === 'string' ? said : (said as { errorKey: string }).errorKey).toBe('auth.error.house-unreachable');
  });
});
