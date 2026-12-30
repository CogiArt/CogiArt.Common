// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { InjectionToken } from '@angular/core';
import { ConversationHost } from './conversation-host.interface';

export const KC_CONVERSATION_HOST = new InjectionToken<ConversationHost>('KC_CONVERSATION_HOST');
