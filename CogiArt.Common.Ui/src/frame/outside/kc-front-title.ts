// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { effect, inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { KcFrontService } from './kc-front.service';

/** The window title belongs to the app in front; a hidden app keeps its own for its return. */
@Injectable()
export class KcFrontTitle extends Title {
  private readonly front = inject(KcFrontService).front;
  private own: string | null = null;

  constructor() {
    super(document);
    effect(() => {
      if (this.front() && this.own !== null) super.setTitle(this.own);
    });
  }

  override setTitle(title: string): void {
    this.own = title;
    if (this.front()) super.setTitle(title);
  }

  override getTitle(): string {
    return this.own ?? super.getTitle();
  }
}
