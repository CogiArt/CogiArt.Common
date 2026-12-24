// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { DataMcpClientService } from './data-mcp-client.service';

const ID = 'a/b 1';
const ENCODED = encodeURIComponent(ID);
const SECRET = 'secret-value-1234';

describe('DataMcpClientService', () => {
  let service: DataMcpClientService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    service = TestBed.inject(DataMcpClientService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('reads the settings, the connections, the tools and an audit page', () => {
    service.settings().subscribe();
    service.connections().subscribe();
    service.tools(ID).subscribe();
    service.audit(2, 20, null).subscribe();
    service.audit(1, 20, 'c1').subscribe();

    http.expectOne({ method: 'GET', url: '/api/mcp-client/settings' }).flush({});
    http.expectOne({ method: 'GET', url: '/api/mcp-client/connections' }).flush([]);
    http.expectOne({ method: 'GET', url: `/api/mcp-client/connections/${ENCODED}/tools` }).flush([]);
    http.expectOne({ method: 'GET', url: '/api/mcp-client/audit?page=2&pageSize=20' }).flush({ items: [], total: 0 });
    http.expectOne({ method: 'GET', url: '/api/mcp-client/audit?page=1&pageSize=20&connectionId=c1' }).flush({ items: [], total: 0 });
  });

  it('sends every write once to its route and the token only in the body', () => {
    service.addConnection({ key: 'mail', name: 'Mail', baseUrl: 'http://127.0.0.1:5100', token: SECRET, reachesOutside: true }).subscribe();
    service.updateConnection(ID, 'Mail', false).subscribe();
    service.changeEndpoint(ID, 'http://127.0.0.1:5200', SECRET).subscribe();
    service.replaceSecret(ID, SECRET).subscribe();
    service.deleteConnection(ID).subscribe();
    service.test(ID).subscribe();
    service.refreshTools(ID).subscribe();
    service.setPolicy(ID, 'Confirm', 'fp-1').subscribe();

    const add = http.expectOne({ method: 'POST', url: '/api/mcp-client/connections' });
    expect(add.request.body).toEqual({ key: 'mail', name: 'Mail', baseUrl: 'http://127.0.0.1:5100', token: SECRET, reachesOutside: true });
    expect(http.expectOne({ method: 'PUT', url: `/api/mcp-client/connections/${ENCODED}` }).request.body).toEqual({ name: 'Mail', enabled: false });
    const endpoint = http.expectOne({ method: 'PUT', url: `/api/mcp-client/connections/${ENCODED}/endpoint` });
    expect(endpoint.request.body).toEqual({ baseUrl: 'http://127.0.0.1:5200', token: SECRET });
    expect(http.expectOne({ method: 'PUT', url: `/api/mcp-client/connections/${ENCODED}/token` }).request.body).toEqual({ token: SECRET });
    http.expectOne({ method: 'DELETE', url: `/api/mcp-client/connections/${ENCODED}` });
    http.expectOne({ method: 'POST', url: `/api/mcp-client/connections/${ENCODED}/test` });
    http.expectOne({ method: 'POST', url: `/api/mcp-client/connections/${ENCODED}/tools/refresh` });
    expect(http.expectOne({ method: 'PUT', url: `/api/mcp-client/tools/${ENCODED}/policy` }).request.body).toEqual({
      policy: 'Confirm',
      fingerprint: 'fp-1',
    });
  });
});
