// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BargeInSetting } from './speech-input.constants';

export type BargeInValue = (typeof BargeInSetting)[keyof typeof BargeInSetting];
