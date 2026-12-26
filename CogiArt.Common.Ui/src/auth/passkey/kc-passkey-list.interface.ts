// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcPasskey } from './kc-passkey.interface';

/** address: where the passkeys of this house work. */
export interface KcPasskeyList {
  readonly address: string;
  readonly maxPasskeys: number;
  readonly items: readonly KcPasskey[];
}
