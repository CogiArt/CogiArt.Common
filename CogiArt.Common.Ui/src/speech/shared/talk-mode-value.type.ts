// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TalkModeSetting } from './speech-input.constants';

export type TalkModeValue = (typeof TalkModeSetting)[keyof typeof TalkModeSetting];
