// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { CreatedMcpToken } from './created-mcp-token.interface';
import { DataMcpService } from './data-mcp.service';
import { McpSettings } from './mcp-settings.interface';
import { McpToken } from './mcp-token.interface';

const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const SETTINGS: McpSettings = {
  route: '/mcp',
  serverName: 'demo',
  tokenPrefix: 'kcm_',
  scopes: ['read', 'write'],
  defaultScope: 'read',
  tokenLifetimeDays: 90,
  maxActiveTokensPerOwner: 5,
};
const TOKEN: McpToken = {
  id: ID,
  label: 'Laptop',
  prefix: 'kcm_ab',
  displaySuffix: 'wxyz',
  scope: 'read',
  state: 'Active',
  createdUtc: '2026-12-01T10:00:00Z',
  expiresUtc: '2027-03-01T10:00:00Z',
  lastUsedUtc: null,
  revokedUtc: null,
};

describe('DataMcpService', () => {
  let api: DataMcpService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    api = TestBed.inject(DataMcpService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the settings with a GET of /api/mcp/settings', () => {
    let settings: McpSettings | null = null;
    api.settings().subscribe((value) => (settings = value));

    const request = http.expectOne('/api/mcp/settings');
    request.flush(SETTINGS);

    expect(request.request.method).toBe('GET');
    expect(settings).toEqual(SETTINGS);
  });

  it('lists the tokens with a GET of /api/mcp/tokens', () => {
    let tokens: readonly McpToken[] = [];
    api.tokens().subscribe((value) => (tokens = value));

    const request = http.expectOne('/api/mcp/tokens');
    request.flush([TOKEN]);

    expect(request.request.method).toBe('GET');
    expect(tokens).toEqual([TOKEN]);
  });

  it('creates a token with a POST of the label and the scope, and gives the answer with the secret', () => {
    let created: CreatedMcpToken | null = null;
    api.createToken({ label: 'Laptop', scope: 'read' }).subscribe((value) => (created = value));

    const request = http.expectOne('/api/mcp/tokens');
    const answer = { id: ID, label: 'Laptop', prefix: 'kcm_ab', displaySuffix: 'wxyz', scope: 'read', createdUtc: 'a', expiresUtc: 'b', token: 'kcm_secret' };
    request.flush(answer, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ label: 'Laptop', scope: 'read' });
    expect(created).toEqual(answer);
  });

  it('revokes a token with a DELETE of its URL-encoded id', () => {
    let done = false;
    api.revokeToken('a/b').subscribe(() => (done = true));

    const request = http.expectOne('/api/mcp/tokens/a%2Fb');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(done).toBe(true);
  });
});
