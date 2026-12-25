// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a page needs to show outside a folded token card. activeTokens is null while the list is not known; wideTokens counts the
 * active tokens of a scope that needs a confirmation; failed says that the list could not be read.
 */
export interface McpTokenAccess {
  readonly activeTokens: number | null;
  readonly wideTokens: number;
  readonly failed: boolean;
  readonly insecureAddress: boolean;
}
