// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from './kc-bar-origin.constants';

export type KcBarOrigin = (typeof KcBarOrigin)[keyof typeof KcBarOrigin];
