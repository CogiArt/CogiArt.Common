// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the MCP access below the app's API base (KC_API_BASE), through the app's HttpClient: read the settings of the
 * MCP endpoint, list the tokens (newest first, never with the secret), create a token (the answer holds the secret once) and revoke
 * one. Every write is sent once, with no retry; headers the app needs come from the app's HttpClient interceptors.
 * @param body - The label and the optional scope of the new token
 * @param tokenId - The id of a token
 */
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { ownProofContext } from '../../auth/own-proof/kc-own-proof-context.helper';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE } from '../../core';
import { CreatedMcpToken } from './created-mcp-token.interface';
import { CreateMcpTokenRequest } from './create-mcp-token-request.interface';
import { McpSettings } from './mcp-settings.interface';
import { McpToken } from './mcp-token.interface';
import { McpRoutes, mcpTokenRoute } from './mcp-routes.constants';

@Injectable({ providedIn: 'root' })
export class DataMcpService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  settings(): Observable<McpSettings> {
    return this.http.get<McpSettings>(this.url(McpRoutes.SETTINGS));
  }

  tokens(): Observable<readonly McpToken[]> {
    return this.http.get<readonly McpToken[]>(this.url(McpRoutes.TOKENS));
  }

  createToken(body: CreateMcpTokenRequest): Observable<CreatedMcpToken> {
    return this.http.post<CreatedMcpToken>(this.url(McpRoutes.TOKENS), body, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.mcpTokenCreate, body.label) });
  }

  revokeToken(tokenId: string, label = ''): Observable<void> {
    return this.http.delete<void>(this.url(mcpTokenRoute(tokenId)), { context: ownProofContext(KC_OWN_PROOF_ACTIONS.mcpTokenRevoke, label) });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
