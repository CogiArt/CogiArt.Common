// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCircle,
  faCircleCheck,
  faCircleXmark,
  faMicrophone,
  faMinus,
  faPlay,
  faSpinner,
  faStop,
  IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { DiagnosticState } from '../shared/diagnostic-state.type';
import { COMMAND_ICONS } from '../../core';

export const SPEECH_MICROPHONE_TEST_ICONS = {
  reload: COMMAND_ICONS.lookUp,
  record: faMicrophone,
  stopRecording: faStop,
  play: faPlay,
  stopPlayback: faStop,
  resetPermission: COMMAND_ICONS.restart,
} as const;

export const DIAGNOSTIC_STATE_ICONS: Readonly<Record<DiagnosticState, IconDefinition>> = {
  pending: faCircle,
  running: faSpinner,
  ok: faCircleCheck,
  failed: faCircleXmark,
  skipped: faMinus,
};
