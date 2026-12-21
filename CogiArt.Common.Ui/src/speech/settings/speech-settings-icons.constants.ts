// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleCheck, faCircleXmark, faSpinner } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const SPEECH_SETTINGS_ICONS = {
  reload: COMMAND_ICONS.lookUp,
  ready: faCircleCheck,
  notReady: faCircleXmark,
  loading: faSpinner,
} as const;
