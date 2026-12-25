// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Where one app of the frame is served: its router prefix and the addresses of its server and files. */
export interface KcFrameAppSource {
  readonly name: string;
  readonly base: string;
  readonly apiBase: string;
  readonly assetBase: string;
  readonly quiet?: boolean;
}
