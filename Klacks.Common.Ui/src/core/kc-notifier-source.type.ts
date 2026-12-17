// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How an app hands its notifier to the library: a ready object, a class the injector builds (and shares with the app), or a
 * factory that runs in the injection context, e.g. () => inject(AppToastService).
 */
import { Type } from '@angular/core';
import { KcNotifierFactory } from './kc-notifier-factory.interface';
import { KcNotifier } from './kc-notifier.interface';

export type KcNotifierSource = KcNotifier | Type<KcNotifier> | KcNotifierFactory;
