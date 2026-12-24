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
import { AuthErrorKeys } from './auth-error-keys.constants';

describe('a refusal of a house session', () => {
  const refused = <T>(service: Type<T>, call: (instance: T) => Observable<{ errorKey: string | null }>): string | null | undefined => {
    TestBed.configureTestingModule({ providers: [service, provideHttpClient(), provideHttpClientTesting()] });
    let errorKey: string | null | undefined;
    call(TestBed.inject(service)).subscribe((value) => (errorKey = value.errorKey));
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.method !== 'GET')
      .flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'not-from-here' } });
    return errorKey;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('arrives as its own text on the MCP tokens', () => {
    expect(refused(McpTokenPageService, (service) => service.createToken('laptop', null))).toBe(AuthErrorKeys.NOT_FROM_HERE);
  });

  it('arrives as its own text on the devices', () => {
    expect(refused(DevicePageService, (service) => service.rename('id', 'laptop'))).toBe(AuthErrorKeys.NOT_FROM_HERE);
  });

  it('arrives as its own text on the connections', () => {
    expect(refused(McpClientPageService, (service) => service.remove('id'))).toBe(AuthErrorKeys.NOT_FROM_HERE);
  });

  it('arrives as its own text on the AI providers', () => {
    const form = { providerId: 'my-ai', providerName: 'My AI', apiKey: '', requiresApiKey: true, baseUrl: 'https://api.example.org/v1/', apiVersion: '', isEnabled: false, priority: 10 };

    expect(refused(LlmSettingsPageService, (service) => service.addProvider(form))).toBe(AuthErrorKeys.NOT_FROM_HERE);
  });
});
