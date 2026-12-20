// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks the element an app projects into the status (status, error, consent or microphone hint line) slot of kc-bar.
 */
import { Directive } from '@angular/core';

@Directive({ selector: '[kcBarStatus]' })
export class KcBarStatusDirective {}
