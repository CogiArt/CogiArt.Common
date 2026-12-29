// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConversationStates } from './conversation.constants';

export type ConversationState = (typeof ConversationStates)[keyof typeof ConversationStates];
