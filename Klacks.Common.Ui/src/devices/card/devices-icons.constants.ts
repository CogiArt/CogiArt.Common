// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faLink, faPen, faPlus, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const DEVICES_ICONS = {
  add: faPlus,
  copy: faCopy,
  copied: faCheck,
  open: faLink,
  rename: faPen,
  revoke: faTrash,
  close: faXmark,
  reload: COMMAND_ICONS.lookUp,
} as const;
