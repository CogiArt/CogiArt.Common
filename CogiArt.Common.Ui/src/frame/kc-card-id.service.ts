// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Gives every card an id of its own, so a card can be named by its heading.
 * @param prefix - Start of the id, for example the selector of the card
 */
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcCardIdService {
  private count = 0;

  next(prefix: string): string {
    this.count += 1;
    return `${prefix}-${this.count}`;
  }
}
