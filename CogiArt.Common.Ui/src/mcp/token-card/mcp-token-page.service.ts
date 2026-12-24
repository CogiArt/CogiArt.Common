// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Zugriff für KI-Werkzeuge": the settings of the MCP endpoint and the list of the tokens, each loaded on its
 * own so one failing read does not hide the other. createToken sends one write and gives the created token (the secret is in it
 * once and is not kept here) or the i18n keys of the refusal (per field for a 400, too many tokens for a 409); revokeToken gives
 * null or the i18n key. A write that worked reloads the list, and so does a 404 on a revoke, so a stale token disappears. An error
 * the app handles itself (KC_ERROR_HANDLED_BY_APP) gives no text. Provided by the card, so the data ends with it.
 * @param settings - The settings of the MCP endpoint; null before the first answer
 * @param tokens - The tokens of the owner, newest first, without the secret
 * @param loading - True while the settings or the list load
 * @param errorKey - i18n key of the first read that failed; null when none failed
 * @param label - The label of the new token
 * @param scope - The chosen scope, null for none
 * @param confirmed - The owner ticked the confirmation a scope of confirmScopes needs; sent only when true
 * @param tokenId - The id of the token to revoke
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus, injectErrorHandledByApp, LoadedResource, statusOf } from '../../core';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { DataMcpService } from '../shared/data-mcp.service';
import { McpSettings } from '../shared/mcp-settings.interface';
import { McpToken } from '../shared/mcp-token.interface';
import { McpWriteResult } from '../shared/mcp-write-result.interface';
import { MCP_WRITE_OK, mcpWriteFailure } from '../shared/mcp-write-failure.helper';

@Injectable()
export class McpTokenPageService {
  private readonly api = inject(DataMcpService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly settingsResource = new LoadedResource<McpSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly tokenResource = new LoadedResource<readonly McpToken[]>(() => this.api.tokens(), [], this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly tokens = this.tokenResource.value;
  readonly tokensAnswered = this.tokenResource.answered;
  readonly loading = computed(() => this.settingsResource.loading() || this.tokenResource.loading());
  readonly errorKey = computed(() => this.settingsResource.errorKey() ?? this.tokenResource.errorKey());

  load(): void {
    this.settingsResource.load();
    this.tokenResource.load();
  }

  createToken(label: string, scope: string | null, confirmed = false): Observable<McpWriteResult> {
    const named = scope === null ? { label } : { label, scope };
    const body = confirmed ? { ...named, confirmed } : named;
    return this.write(this.api.createToken(body).pipe(map((created): McpWriteResult => ({ ...MCP_WRITE_OK, created }))));
  }

  revokeToken(tokenId: string, label = ''): Observable<McpWriteResult> {
    return this.write(this.api.revokeToken(tokenId, label).pipe(map(() => MCP_WRITE_OK)));
  }

  private write(call: Observable<McpWriteResult>): Observable<McpWriteResult> {
    return call.pipe(
      tap(() => this.tokenResource.load()),
      catchError((error: unknown) => {
        if (this.handledByApp(error)) return of<McpWriteResult>({ ...MCP_WRITE_OK, handledByApp: true });
        const status = statusOf(error);
        const refusedKey = authFailure(error).errorKey;
        if (refusedKey === AuthErrorKeys.FRESH_SIGN_IN || refusedKey === AuthErrorKeys.PROOF_NEEDED || refusedKey === AuthErrorKeys.NOT_FROM_HERE || refusedKey === AuthErrorKeys.HOUSE_UNREACHABLE) return of<McpWriteResult>({ ...MCP_WRITE_OK, errorKey: refusedKey });
        if (status === HttpStatus.NOT_FOUND) this.tokenResource.load();
        return of(mcpWriteFailure(status, error instanceof HttpErrorResponse ? error.error : null));
      }),
    );
  }
}
