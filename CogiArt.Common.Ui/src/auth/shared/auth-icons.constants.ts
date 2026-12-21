// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const AUTH_ICONS = {
  copy: faCopy,
  copied: faCheck,
  reload: COMMAND_ICONS.lookUp,
} as const;