// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcRoleGuessReason } from './kc-role-guess-reason.constants';

export type KcRoleGuessReason = (typeof KcRoleGuessReason)[keyof typeof KcRoleGuessReason];
