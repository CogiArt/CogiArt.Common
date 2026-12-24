// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** How a request reached the house, which is also the only way its answer may take. */
export type KcHouseAsk = { readonly request: string; readonly way: 'browser' } | { readonly request: string; readonly askingOrigin: string };
