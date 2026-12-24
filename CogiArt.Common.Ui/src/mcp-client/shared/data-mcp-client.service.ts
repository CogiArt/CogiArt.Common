// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the McpClient area below the app's API base (KC_API_BASE), through the app's HttpClient: the settings, the connections
 * (add, rename and switch, change the address with a new token, replace the token, delete, test, refresh the tools), the tools of a
 * connection, the policy of a tool and one page of the audit. A token goes only into a request body, never into a URL. Every write is
 * sent once, with no retry.
 * @param body - The key, name, address and token of a new connection
 * @param connectionId - The id of a connection
 * @param secret - The token of the other app, sent in the body only
 * @param toolId - The id of a tool
 * @param fingerprint - The fingerprint of the tool the owner looked at (seenFingerprint)
 * @param page - The audit page, counted from 1
 * @param pageSize - The rows per audit page (the API caps it at 100)
 */
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { ownProofContext, ownProofTarget } from '../../auth/own-proof/kc-own-proof-context.helper';
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { AddMcpClientConnectionRequest } from './add-mcp-client-connection-request.interface';
import { McpClientAuditPage } from './mcp-client-audit-page.interface';
import { McpClientCheckResult } from './mcp-client-check-result.interface';
import { McpClientConnection } from './mcp-client-connection.interface';
import {
  mcpClientConnectionRoute,
  mcpClientEndpointRoute,
  mcpClientPolicyRoute,
  mcpClientRefreshRoute,
  McpClientRoutes,
  mcpClientSecretRoute,
  mcpClientTestRoute,
  mcpClientToolsRoute,
} from './mcp-client-routes.constants';
import { McpClientSettings } from './mcp-client-settings.interface';
import { MCP_CLIENT_POLICY_KEYS } from './mcp-client-text-keys.constants';
import { McpClientToolPolicy } from './mcp-client-tool-policy.type';
import { McpClientTool } from './mcp-client-tool.interface';

const CONNECTION_ID_PARAM = 'connectionId';

@Injectable({ providedIn: 'root' })
export class DataMcpClientService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  settings(): Observable<McpClientSettings> {
    return this.http.get<McpClientSettings>(this.url(McpClientRoutes.SETTINGS));
  }

  connections(): Observable<readonly McpClientConnection[]> {
    return this.http.get<readonly McpClientConnection[]>(this.url(McpClientRoutes.CONNECTIONS));
  }

  addConnection(body: AddMcpClientConnectionRequest): Observable<McpClientConnection> {
    return this.http.post<McpClientConnection>(this.url(McpClientRoutes.CONNECTIONS), body, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.connectionAdd, ownProofTarget(body.name, body.baseUrl)) });
  }

  updateConnection(connectionId: string, name: string, enabled: boolean, reachesOutside?: boolean): Observable<void> {
    return this.http.put<void>(this.url(mcpClientConnectionRoute(connectionId)), { name, enabled, reachesOutside }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.connectionUpdate, name) });
  }

  changeEndpoint(connectionId: string, baseUrl: string, secret: string): Observable<void> {
    return this.http.put<void>(this.url(mcpClientEndpointRoute(connectionId)), { baseUrl, token: secret }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.connectionUpdate, ownProofTarget('', baseUrl)) });
  }

  replaceSecret(connectionId: string, secret: string, name = ''): Observable<void> {
    return this.http.put<void>(this.url(mcpClientSecretRoute(connectionId)), { token: secret }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.connectionSecret, name) });
  }

  deleteConnection(connectionId: string, name = ''): Observable<void> {
    return this.http.delete<void>(this.url(mcpClientConnectionRoute(connectionId)), { context: ownProofContext(KC_OWN_PROOF_ACTIONS.connectionDelete, name) });
  }

  test(connectionId: string): Observable<McpClientCheckResult> {
    return this.http.post<McpClientCheckResult>(this.url(mcpClientTestRoute(connectionId)), null);
  }

  refreshTools(connectionId: string): Observable<McpClientCheckResult> {
    return this.http.post<McpClientCheckResult>(this.url(mcpClientRefreshRoute(connectionId)), null);
  }

  tools(connectionId: string): Observable<readonly McpClientTool[]> {
    return this.http.get<readonly McpClientTool[]>(this.url(mcpClientToolsRoute(connectionId)));
  }

  setPolicy(toolId: string, policy: McpClientToolPolicy, fingerprint: string | null, toolName = ''): Observable<void> {
    return this.http.put<void>(this.url(mcpClientPolicyRoute(toolId)), { policy, fingerprint }, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.toolPolicy, toolName, [MCP_CLIENT_POLICY_KEYS[policy]]) });
  }

  audit(page: number, pageSize: number, connectionId: string | null): Observable<McpClientAuditPage> {
    const params = new HttpParams({ fromObject: { page, pageSize } });
    return this.http.get<McpClientAuditPage>(this.url(McpClientRoutes.AUDIT), {
      params: connectionId === null ? params : params.set(CONNECTION_ID_PARAM, connectionId),
    });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
