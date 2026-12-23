// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcPageLoader {
  readonly origin: string;
  readonly baseUri: string;
  assign(url: string): void;
  reachable(url: string): Promise<boolean>;
}
