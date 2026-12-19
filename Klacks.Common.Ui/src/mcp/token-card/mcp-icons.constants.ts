// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faEyeSlash, faTrash, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const MCP_ICONS = {
  copy: faCopy,
  copied: faCheck,
  hide: faEyeSlash,
  revoke: faTrash,
  warning: faTriangleExclamation,
  reload: COMMAND_ICONS.lookUp,
} as const;
