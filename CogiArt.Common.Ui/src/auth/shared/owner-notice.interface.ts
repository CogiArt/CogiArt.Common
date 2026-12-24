// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** An open notice to the owner; kind is a name of OWNER_NOTICE_KEYS or one this version does not know, name comes from outside. */
export interface OwnerNotice {
  readonly id: string;
  readonly kind: string;
  readonly name: string;
  readonly occurredUtc: string;
}
