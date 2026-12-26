// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LocationStrategy } from '@angular/common';
import { Injectable } from '@angular/core';

/**
 * The addresses of an app that is shown inside another app's page: its router moves as always, the address of the browser stays
 * the other app's.
 */
@Injectable()
export class KcQuietLocationStrategy extends LocationStrategy {
  private url = '';

  /** The page the app starts on. */
  startAt(url: string): this {
    this.url = url;
    return this;
  }

  override path(): string {
    return this.url;
  }

  override prepareExternalUrl(internal: string): string {
    return internal;
  }

  override getState(): unknown {
    return null;
  }

  override pushState(_state: unknown, _title: string, url: string, queryParams: string): void {
    this.url = url + (queryParams ? `?${queryParams}` : '');
  }

  override replaceState(state: unknown, title: string, url: string, queryParams: string): void {
    this.pushState(state, title, url, queryParams);
  }

  override forward(): void {
    return;
  }

  override back(): void {
    return;
  }

  override onPopState(): void {
    return;
  }

  override getBaseHref(): string {
    return '';
  }
}
