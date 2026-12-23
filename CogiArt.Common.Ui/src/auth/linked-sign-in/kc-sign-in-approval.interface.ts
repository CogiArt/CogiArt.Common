// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcSignInApprovalStatus } from './kc-sign-in-approval-status.type';

export interface KcSignInApproval {
  readonly status: KcSignInApprovalStatus;
  readonly release?: string;
}
