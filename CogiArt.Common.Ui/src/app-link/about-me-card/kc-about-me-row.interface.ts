// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeField } from '../shared/about-me-field.interface';
import { AboutMeFieldLook } from './kc-about-me-field-look.interface';

export interface AboutMeRow extends AboutMeField, AboutMeFieldLook {}
