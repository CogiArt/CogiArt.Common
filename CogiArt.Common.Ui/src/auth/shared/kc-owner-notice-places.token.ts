// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The places of the app a notice can lead to. Without it, or for a place it does not name, a notice has no way button. */
import { InjectionToken } from '@angular/core';
import { KcOwnerNoticePlaces } from './kc-owner-notice-places.interface';

export const KC_OWNER_NOTICE_PLACES = new InjectionToken<KcOwnerNoticePlaces>('KC_OWNER_NOTICE_PLACES');
