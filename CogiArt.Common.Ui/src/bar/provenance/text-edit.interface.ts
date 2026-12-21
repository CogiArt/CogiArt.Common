// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface TextEdit {
  start: number;
  end: number;
  inserted: string;
}
