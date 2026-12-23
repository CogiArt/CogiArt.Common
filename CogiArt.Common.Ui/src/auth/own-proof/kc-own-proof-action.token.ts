// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The lines the proof dialog shows for a request, as translation keys: what the person confirms. Empty: the general text only.
 */
import { HttpContextToken } from '@angular/common/http';

export const KC_OWN_PROOF_ACTION = new HttpContextToken<readonly string[]>(() => []);
