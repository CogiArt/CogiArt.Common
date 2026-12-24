// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Runs run once after ms; the returned function takes it back. */
export type KcHouseClock = (run: () => void, ms: number) => () => void;
