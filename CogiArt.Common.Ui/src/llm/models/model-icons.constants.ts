// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faPlus, faPowerOff, faSpinner, faToggleOff, faToggleOn, faTrash } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const MODEL_ICONS = {
  add: faPlus,
  updateList: COMMAND_ICONS.updateList,
  syncing: faSpinner,
  switchModel: faPowerOff,
  remove: faTrash,
  on: faToggleOn,
  off: faToggleOff,
} as const;
