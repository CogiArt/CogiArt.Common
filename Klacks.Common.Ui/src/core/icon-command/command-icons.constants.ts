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
 * - roleListen: an ear; the role that listens (shown at the start of the bar)
 * - roleWrite: a pair of lips; the role that writes
 * - roleConduct: a brain; the role that conducts the other roles
 * - grip: a vertical grip; the handle for moving the bar
 * - fold: an angle pointing right; folds the bar away
 * - send: a paper plane; sends the text of the bar
 * - stop: a square; stops a running answer or recording
 * - conversation: speech bubbles; shows or hides the conversation
 * - microphone: a microphone; starts or stops speaking
 * - close: a cross; closes the panel
 * - clear: a bin; clears the conversation of the panel to begin a new one
 * The three role symbols are own drawings of the library (see own-icons), not Font Awesome symbols.
 */
import {
  faAngleRight,
  faBackwardStep,
  faCloudArrowDown,
  faComments,
  faCompass,
  faGripVertical,
  faMagnifyingGlass,
  faMicrophone,
  faPaperPlane,
  faRotateLeft,
  faStop,
  faTrash,
  faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { KC_BRAIN_ICON } from './own-icons/kc-brain.icon';
import { KC_EAR_ICON } from './own-icons/kc-ear.icon';
import { KC_MOUTH_ICON } from './own-icons/kc-mouth.icon';

export const COMMAND_ICONS = {
  lookUp: faMagnifyingGlass,
  discover: faCompass,
  restart: faBackwardStep,
  updateList: faCloudArrowDown,
  undo: faRotateLeft,
  roleListen: KC_EAR_ICON,
  roleWrite: KC_MOUTH_ICON,
  roleConduct: KC_BRAIN_ICON,
  grip: faGripVertical,
  fold: faAngleRight,
  send: faPaperPlane,
  stop: faStop,
  conversation: faComments,
  microphone: faMicrophone,
  close: faXmark,
  clear: faTrash,
} as const;
