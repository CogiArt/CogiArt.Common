// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The source of the shared settings as this app's connection says it, kept for every card that names it or leads there. Null
 * until a status was read and after the connection ended.
 * @param source - Name and address of the source
 * @param set - Takes what the latest status said
 */
import { Injectable, signal } from '@angular/core';
import { KcLinkedSource } from './kc-linked-source.interface';

@Injectable({ providedIn: 'root' })
export class KcLinkedSourceService {
  private readonly value = signal<KcLinkedSource | null>(null);

  readonly source = this.value.asReadonly();

  set(source: KcLinkedSource | null): void {
    this.value.set(source);
  }
}
