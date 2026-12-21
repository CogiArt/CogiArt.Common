// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcConfirmDialogOptions {
  readonly titleKey: string;
  readonly messageKey: string;
  readonly messageParams?: Readonly<Record<string, unknown>>;
  readonly confirmKey: string;
}
