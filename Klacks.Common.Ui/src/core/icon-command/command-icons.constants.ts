// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vocabulary of command symbols that carry a meaning across the cards of the library: one meaning, one symbol, and a symbol
 * never stands for two meanings.
 * - lookUp: a magnifying glass; looks something up and changes nothing: read a view again, check a state again, ask again after a
 *   connection problem
 * - discover: a compass; opens a search for things that can be added (e.g. known providers), adds nothing by itself
 * - restart: a step back to the start; begins a thing again from the beginning
 * - updateList: a cloud with an arrow down; fetches a current list from a provider
 * - undo: an arrow turning left; puts an earlier or original value back
 */
import { faBackwardStep, faCloudArrowDown, faCompass, faMagnifyingGlass, faRotateLeft } from '@fortawesome/free-solid-svg-icons';

export const COMMAND_ICONS = {
  lookUp: faMagnifyingGlass,
  discover: faCompass,
  restart: faBackwardStep,
  updateList: faCloudArrowDown,
  undo: faRotateLeft,
} as const;
