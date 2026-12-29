// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface LlmModel {
  /** The database id: what a window step is about. */
  readonly id: string;
  readonly modelId: string;
  readonly modelName: string;
  readonly apiModelId: string;
  readonly providerId: string;
  readonly isEnabled: boolean;
  readonly isDefault: boolean;
}
