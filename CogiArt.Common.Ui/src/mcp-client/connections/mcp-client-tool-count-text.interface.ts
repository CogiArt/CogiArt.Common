// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** One part of the tool line of a connection: the text key and the number it names. */
export interface McpClientToolCountText {
  readonly key: string;
  readonly count: number;
}
