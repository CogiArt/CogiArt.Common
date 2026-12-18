// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A refusal as a card shows it: the i18n key and its parameters.
 */
export interface AuthErrorText {
  readonly key: string;
  readonly params: Readonly<Record<string, number | string>>;
}
