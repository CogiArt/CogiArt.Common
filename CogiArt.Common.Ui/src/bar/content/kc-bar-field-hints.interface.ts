// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcBarFieldHints {
  readonly label?: string | null;
  readonly placeholder?: string | null;
  readonly maxLength?: number;
  /** Ctrl+Enter and Meta+Enter send too; read by a frame that draws the field. */
  readonly modifierSends?: boolean;
}
