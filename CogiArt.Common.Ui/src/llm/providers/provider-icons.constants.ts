// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleExclamation, faKey, faMinus, faPen, faPlus, faToggleOff, faToggleOn, faTrash, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const PROVIDER_ICONS = {
  keyStored: faKey,
  keyMissing: faTriangleExclamation,
  keyUnreadable: faCircleExclamation,
  keyNotNeeded: faMinus,
  on: faToggleOn,
  off: faToggleOff,
  edit: faPen,
  add: faPlus,
  discover: COMMAND_ICONS.discover,
  remove: faTrash,
} as const;
