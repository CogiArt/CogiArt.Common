// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faPen, faPlus, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';
import { COMMAND_ICONS } from '../../core';

export const SPEECH_GLOSSARY_ICONS = {
  add: faPlus,
  edit: faPen,
  remove: faTrash,
  save: faCheck,
  cancel: faXmark,
  reload: COMMAND_ICONS.lookUp,
} as const;
