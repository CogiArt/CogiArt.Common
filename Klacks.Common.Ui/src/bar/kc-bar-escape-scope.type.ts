// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarEscapeScope } from './kc-bar.constants';

export type KcBarEscapeScopeName = (typeof KcBarEscapeScope)[keyof typeof KcBarEscapeScope];
