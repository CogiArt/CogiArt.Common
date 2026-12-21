// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SynthesisFailure } from './speech.constants';

export type SynthesisFailureName = (typeof SynthesisFailure)[keyof typeof SynthesisFailure];
