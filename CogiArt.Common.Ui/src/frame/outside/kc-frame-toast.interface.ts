// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A toast of an app, for the frame around it to draw. */
export interface KcFrameToast {
  readonly kind: 'message' | 'hint' | 'alarm';
  readonly text: string;
  readonly actionText?: string;
  readonly act?: () => void;
}
