// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the app gives the conversation mode.
 * @param send - Sends one turn; false when it cannot be sent now (the turn is then dropped, never kept or sent later)
 * @param cardOpen - A card waits for a click of the person; nothing said meanwhile is heard
 * @param stopRun - Ends the running answer of the app
 */
import { Signal } from '@angular/core';
import { ConversationTurn } from './conversation-turn.interface';

export interface ConversationHost {
  readonly cardOpen: Signal<boolean>;
  send(turn: ConversationTurn): boolean;
  stopRun(): void;
}
