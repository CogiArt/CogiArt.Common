// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcShellRun {
  readonly origin: 'Typed' | 'Dictated' | 'Foreign';
  readonly text: string;
}
