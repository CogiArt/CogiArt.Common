// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The numbers of the device card: the longest label the API accepts, how often the pairing panel asks for the code state and how often
 * its countdown ticks.
 */
export const DevicesLimits = {
  LABEL_MAX_LENGTH: 40,
  POLL_INTERVAL_MS: 2000,
  TICK_INTERVAL_MS: 1000,
} as const;
