// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of a write of the device card: the i18n keys of the refusal (per field for a 400, for the whole card otherwise), or that
 * the session ended or the app handled the error itself (no text then).
 */
export interface DevicesWriteResult {
  readonly labelErrorKey: string | null;
  readonly scopeErrorKey: string | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
  readonly handledByApp?: boolean;
}
