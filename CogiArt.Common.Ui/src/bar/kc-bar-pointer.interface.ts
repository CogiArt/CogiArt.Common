// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcBarPointer {
  readonly pointerId: number;
  readonly clientX: number;
  readonly clientY: number;
  readonly cancelled: boolean;
}
