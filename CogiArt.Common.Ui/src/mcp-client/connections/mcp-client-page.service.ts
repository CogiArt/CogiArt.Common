// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the connections card: the settings of the area and the list of connections, each loaded on its own so one failing read
 * does not hide the other, and the tools of the one connection whose tools panel is open. Writes: add, rename and switch, change the
 * address (with a new token), replace the token, delete, test, refresh the tools, set a tool's policy. A write that worked reloads the
 * list (and the open tools when they may have changed); a 404 reloads the list too, so a stale connection disappears; a tool that changed
 * while the owner looked at it reloads the tools. A refusal of the recovery restriction marks the page restricted, so the card disables
 * its writes. An error the app handles itself (KC_ERROR_HANDLED_BY_APP, e.g. the fresh sign-in) gives no text. A token passes through
 * as a parameter into the request body only and is never kept here. Provided by the card, so the data ends with it.
 * @param key - The short key of a new connection
 * @param name - The owner's name of a connection
 * @param baseUrl - The address of the other app's tool server
 * @param secret - The token of the other app, passed straight into the request body
 * @param connection - A connection of the list
 * @param connectionId - The id of a connection; null closes the tools panel
 * @param tool - A tool of the open tools panel
 * @param policy - The policy the owner chose for the tool
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { OWN_PROOF_VALUE } from '../../auth/own-proof/kc-own-proof.constants';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { HttpStatus, injectErrorHandledByApp, LoadedResource, statusOf } from '../../core';
import { DataMcpClientService } from '../shared/data-mcp-client.service';
import { McpClientErrorKeys } from '../shared/mcp-client-error-keys.constants';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { MCP_CLIENT_FRESH_SIGN_IN_HEADER, MCP_CLIENT_FRESH_SIGN_IN_REQUIRED } from '../shared/mcp-client-routes.constants';
import { McpClientSettings } from '../shared/mcp-client-settings.interface';
import { McpClientToolPolicy } from '../shared/mcp-client-tool-policy.type';
import { McpClientTool } from '../shared/mcp-client-tool.interface';
import { MCP_CLIENT_WRITE_OK, mcpClientWriteFailure } from '../shared/mcp-client-write-failure.helper';
import { McpClientCheckAnswer } from './mcp-client-check-answer.interface';
import { McpClientToolList } from './mcp-client-tool-list.interface';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';

@Injectable()
export class McpClientPageService {
  private readonly api = inject(DataMcpClientService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly openToolsId = signal<string | null>(null);
  private readonly restrictedState = signal(false);

  private readonly settingsResource = new LoadedResource<McpClientSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly connectionResource = new LoadedResource<readonly McpClientConnection[]>(() => this.api.connections(), [], this.destroyRef);
  private readonly toolResource = new LoadedResource<McpClientToolList>(
    () => this.toolsOfOpen(),
    { connectionId: null, tools: [] },
    this.destroyRef,
  );

  private readonly toolsOfOpenConnection = computed(() => {
    const open = this.openToolsId();
    return open !== null && this.toolResource.value().connectionId === open;
  });

  readonly settings = this.settingsResource.value;
  readonly onServer = computed(() => this.settings()?.plainHttpAllowed === false);
  readonly addressHintKey = computed(() => (this.onServer() ? 'mcp-client.add.address-hint-server' : 'mcp-client.add.address-hint'));
  readonly connections = this.connectionResource.value;
  readonly connectionsAnswered = this.connectionResource.answered;
  readonly loading = computed(() => this.settingsResource.loading() || this.connectionResource.loading());
  readonly errorKey = computed(() => this.settingsResource.errorKey() ?? this.connectionResource.errorKey());
  readonly toolsFor = this.openToolsId.asReadonly();
  readonly tools = computed(() => (this.toolsOfOpenConnection() ? this.toolResource.value().tools : []));
  readonly toolsLoading = this.toolResource.loading;
  readonly toolsAnswered = computed(() => this.toolResource.answered() && this.toolsOfOpenConnection());
  readonly toolsErrorKey = this.toolResource.errorKey;
  readonly restricted = this.restrictedState.asReadonly();

  load(): void {
    this.settingsResource.load();
    this.connectionResource.load();
  }

  openTools(connectionId: string | null): void {
    this.openToolsId.set(connectionId);
    if (connectionId !== null) this.toolResource.load();
  }

  reloadTools(): void {
    if (this.openToolsId() !== null) this.toolResource.load();
  }

  add(key: string, name: string, baseUrl: string, secret: string, reachesOutside: boolean): Observable<McpClientWriteResult> {
    return this.run(this.api.addConnection({ key: key.trim(), name: name.trim(), baseUrl: baseUrl.trim(), token: secret, reachesOutside }), null).pipe(
      map(({ value, result }) => (value === null ? result : { ...result, connectionId: value.id })),
    );
  }

  update(connection: McpClientConnection, name: string, enabled: boolean, reachesOutside?: boolean): Observable<McpClientWriteResult> {
    return this.write(this.api.updateConnection(connection.id, name.trim(), enabled, reachesOutside), null);
  }

  changeEndpoint(connectionId: string, baseUrl: string, secret: string): Observable<McpClientWriteResult> {
    return this.write(this.api.changeEndpoint(connectionId, baseUrl.trim(), secret), connectionId);
  }

  replaceSecret(connectionId: string, secret: string, name = ''): Observable<McpClientWriteResult> {
    return this.write(this.api.replaceSecret(connectionId, secret, name), null);
  }

  remove(connectionId: string, name = ''): Observable<McpClientWriteResult> {
    return this.write(this.api.deleteConnection(connectionId, name), null).pipe(
      tap((result) => {
        const deleted = result.errorKey === null && !result.sessionEnded && result.handledByApp !== true;
        if (deleted && this.openToolsId() === connectionId) this.openToolsId.set(null);
      }),
    );
  }

  test(connectionId: string): Observable<McpClientCheckAnswer> {
    return this.run(this.api.test(connectionId), null).pipe(map(({ value, result }) => ({ check: value, result })));
  }

  refresh(connectionId: string): Observable<McpClientCheckAnswer> {
    return this.run(this.api.refreshTools(connectionId), connectionId).pipe(map(({ value, result }) => ({ check: value, result })));
  }

  setPolicy(tool: McpClientTool, policy: McpClientToolPolicy): Observable<McpClientWriteResult> {
    return this.write(this.api.setPolicy(tool.id, policy, tool.seenFingerprint, tool.name), this.openToolsId());
  }

  private toolsOfOpen(): Observable<McpClientToolList> {
    const connectionId = this.openToolsId() ?? '';
    return this.api.tools(connectionId).pipe(map((tools) => ({ connectionId, tools })));
  }

  private write(call: Observable<unknown>, toolsOf: string | null): Observable<McpClientWriteResult> {
    return this.run(call, toolsOf).pipe(map(({ result }) => result));
  }

  private run<TValue>(
    call: Observable<TValue>,
    toolsOf: string | null,
  ): Observable<{ readonly value: TValue | null; readonly result: McpClientWriteResult }> {
    return call.pipe(
      map((value) => ({ value, result: MCP_CLIENT_WRITE_OK })),
      tap(() => {
        this.connectionResource.load();
        if (toolsOf !== null && toolsOf === this.openToolsId()) this.toolResource.load();
      }),
      catchError((error: unknown) => of({ value: null, result: this.failure(error) })),
    );
  }

  private failure(error: unknown): McpClientWriteResult {
    if (this.handledByApp(error)) return { ...MCP_CLIENT_WRITE_OK, handledByApp: true };
    const status = statusOf(error);
    if (error instanceof HttpErrorResponse && status === HttpStatus.FORBIDDEN && error.headers.get(MCP_CLIENT_FRESH_SIGN_IN_HEADER) === OWN_PROOF_VALUE) {
      return { ...MCP_CLIENT_WRITE_OK, errorKey: AuthErrorKeys.PROOF_NEEDED };
    }
    const atHouse = authFailure(error).errorKey;
    if (atHouse === AuthErrorKeys.NOT_FROM_HERE || atHouse === AuthErrorKeys.HOUSE_UNREACHABLE) return { ...MCP_CLIENT_WRITE_OK, errorKey: atHouse };
    const result = mcpClientWriteFailure(
      status,
      error instanceof HttpErrorResponse ? error.error : null,
      error instanceof HttpErrorResponse && error.headers.get(MCP_CLIENT_FRESH_SIGN_IN_HEADER) === MCP_CLIENT_FRESH_SIGN_IN_REQUIRED,
    );
    if (status === HttpStatus.NOT_FOUND) {
      this.connectionResource.load();
      this.reloadTools();
    }
    if (result.toolChanged) this.reloadTools();
    if (result.restricted) this.restrictedState.set(true);
    return this.onServer() && result.fieldErrorKeys.BaseUrl !== undefined
      ? { ...result, fieldErrorKeys: { ...result.fieldErrorKeys, BaseUrl: McpClientErrorKeys.BASE_URL_SERVER } }
      : result;
  }
}
