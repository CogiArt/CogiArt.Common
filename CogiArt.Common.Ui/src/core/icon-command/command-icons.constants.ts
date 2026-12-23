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
 * - grip: a vertical grip; the handle for moving the bar
 * - fold: an angle pointing right; folds the bar away
 * - send: a paper plane; sends the text of the bar
 * - stop: a square; stops a running answer or recording
 * - conversation: speech bubbles; shows or hides the conversation
 * - microphone: a microphone; starts or stops speaking
 * - spinner: a spinner (turns while shown); something is starting or being sent and nothing can be done yet
 * - close: a cross; closes the panel
 * - remove: a cross in a circle; takes one entry out of a list or a field (label common.remove)
 * - clear: a bin; clears the conversation of the panel to begin a new one
 */
import {
  faAngleRight,
  faBackwardStep,
  faCircleXmark,
  faCloudArrowDown,
  faComments,
  faCompass,
  faGripVertical,
  faMagnifyingGlass,
  faMicrophone,
  faPaperPlane,
  faRotateLeft,
  faSpinner,
  faStop,
  faTrash,
  faXmark,
} from '@fortawesome/free-solid-svg-icons';

export const COMMAND_ICONS = {
  lookUp: faMagnifyingGlass,
  discover: faCompass,
  restart: faBackwardStep,
  updateList: faCloudArrowDown,
  undo: faRotateLeft,
  grip: faGripVertical,
  fold: faAngleRight,
  send: faPaperPlane,
  stop: faStop,
  conversation: faComments,
  microphone: faMicrophone,
  spinner: faSpinner,
  close: faXmark,
  clear: faTrash,
  remove: faCircleXmark,
} as const;
