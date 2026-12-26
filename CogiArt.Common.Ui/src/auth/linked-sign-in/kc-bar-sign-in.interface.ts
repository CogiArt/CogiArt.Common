// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcBarSignIn {
  /** The bar got the focus or became visible; call it after the session state was loaded again. */
  retry(): void;
  /** The person asks to sign in. */
  signIn(): void;
}
