// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One model a task can be given: its id, its name, the name of its provider and whether it looks like a slow reasoning model.
 */
export interface TaskModelOption {
  readonly modelId: string;
  readonly modelName: string;
  readonly providerName: string;
  readonly slow: boolean;
}
