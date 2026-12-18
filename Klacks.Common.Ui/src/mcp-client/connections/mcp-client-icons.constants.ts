// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCheck,
  faEllipsisVertical,
  faKey,
  faLink,
  faListCheck,
  faPen,
  faPlay,
  faPlus,
  faPowerOff,
  faRotate,
  faTrash,
  faXmark,
} from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const MCP_CLIENT_ICONS = {
  add: faPlus,
  close: faXmark,
  test: faPlay,
  refresh: faRotate,
  toggle: faPowerOff,
  rename: faPen,
  secret: faKey,
  address: faLink,
  remove: faTrash,
  tools: faListCheck,
  more: faEllipsisVertical,
  save: faCheck,
  reload: COMMAND_ICONS.lookUp,
} as const;
