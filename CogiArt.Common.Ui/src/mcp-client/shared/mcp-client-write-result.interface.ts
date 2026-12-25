// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of a write of the McpClient cards: the i18n keys of the refused fields of a 400 (by API field name), the key for the whole
 * card otherwise, whether the tool changed while the owner looked at it (the tool list must be read again), whether the refusal was the
 * recovery restriction, or that the session ended or the app handled the error itself (no text then). After a connection was added it names that connection.
 */
import { McpClientField } from './mcp-client-field.type';

export interface McpClientWriteResult {
  readonly fieldErrorKeys: Readonly<Partial<Record<McpClientField, string>>>;
  readonly errorKey: string | null;
  readonly toolChanged: boolean;
  readonly restricted: boolean;
  readonly sessionEnded: boolean;
  readonly handledByApp?: boolean;
  readonly connectionId?: string;
}
