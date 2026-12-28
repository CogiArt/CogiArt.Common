// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface LlmAdministration {
  readonly providerSettingsLocked: boolean;
  readonly allowKeyOverPlainHttp?: boolean;
  /** True where removing a provider takes its own proof; its dialog then is the only question. */
  readonly proofPerChange?: boolean;
}
