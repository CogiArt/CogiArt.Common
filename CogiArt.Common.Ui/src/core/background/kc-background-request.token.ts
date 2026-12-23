// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Request context that marks a request as running without the person doing anything (polling, sync, a bell, a silent sign-in).
 * False unless set, so a click or input never carries the header.
 */
import { HttpContextToken } from '@angular/common/http';

export const KC_BACKGROUND_REQUEST = new HttpContextToken<boolean>(() => false);
