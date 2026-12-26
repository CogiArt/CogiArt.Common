// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLlmWindowSteps } from './llm-window-step.constants';

export type KcLlmWindowStepKind = (typeof KcLlmWindowSteps)[keyof typeof KcLlmWindowSteps];
