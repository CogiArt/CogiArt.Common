// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AppLinkAddressChange {
  readonly providerName: string;
  readonly oldAddress: string;
  readonly newAddress: string;
  readonly changedUtc: string;
}
